[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$KeyVaultName,
    [Parameter(Mandatory = $true)][string]$PostgresFqdn,
    [string]$PostgresAdminUser = 'azmiu_admin',
    [string]$DatabaseName = 'azmiu',
    # Verilmeyen deyerler interaktiv sorusulur (ekranda gorunmur).
    [SecureString]$PostgresPassword,
    [SecureString]$SmtpPassword,
    [SecureString]$SeedAdminPassword,
    [SecureString]$GhcrPat,
    [switch]$SkipGhcr,
    # JwtKey yalniz yoxdursa yaradilir; rotasiya butun istifadecileri cixis etdirir.
    [switch]$RotateJwtKey,
    # Oz hesabiniza "Key Vault Secrets Officer" rolu verilir (bir defe lazimdir).
    [switch]$GrantSelf
)

$ErrorActionPreference = 'Stop'
$env:PYTHONIOENCODING = 'utf-8'
$env:PYTHONUTF8 = '1'

function New-RandomKey([int]$bytes = 48) {
    $buffer = New-Object byte[] $bytes
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($buffer)
    return [Convert]::ToBase64String($buffer)
}

function Set-Secret([string]$name, [string]$value) {
    # Deyer emr setrine yazilmir (proses siyahisinda gorunmesin) - muveqqeti fayldan oxunur.
    $tmp = [IO.Path]::GetTempFileName()
    try {
        [IO.File]::WriteAllText($tmp, $value, (New-Object Text.UTF8Encoding($false)))
        az keyvault secret set --vault-name $KeyVaultName --name $name --file $tmp --encoding utf-8 --output none
        if ($LASTEXITCODE -ne 0) { throw "$name secret-i yazila bilmedi. RBAC rolunuzu yoxlayin (Key Vault Secrets Officer teleb olunur, -GrantSelf)." }
    } finally {
        Remove-Item $tmp -Force -ErrorAction SilentlyContinue
    }
    Write-Host "  $name : yazildi"
}

function Get-Plain([SecureString]$secure, [string]$prompt) {
    if ($null -eq $secure) { $secure = Read-Host $prompt -AsSecureString }
    return [Runtime.InteropServices.Marshal]::PtrToStringAuto(
        [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure))
}

function Test-SecretExists([string]$name) {
    $id = "$(az keyvault secret list --vault-name $KeyVaultName --query "[?name=='$name'].id | [0]" --output tsv --only-show-errors)".Trim()
    return -not [string]::IsNullOrWhiteSpace($id)
}

if ($GrantSelf) {
    Write-Host '=== Key Vault Secrets Officer rolu ===' -ForegroundColor Cyan
    # PowerShell 5.1-de "az ... -o tsv" cavabinin sonunda CR qala bilir; scope kimi otuculende ARM resursu tapmir.
    $myId = "$(az ad signed-in-user show --query id --output tsv)".Trim()
    $kvId = "$(az keyvault show --name $KeyVaultName --query id --output tsv)".Trim()

    $existing = "$(az role assignment list --assignee $myId --scope $kvId --role 'Key Vault Secrets Officer' --query '[0].id' --output tsv --only-show-errors)".Trim()
    if (-not [string]::IsNullOrWhiteSpace($existing)) {
        Write-Host '  Rol artiq verilib.'
    } else {
        # Yeni yaradilmis Key Vault RBAC servisinde bir nece deqiqe gorunmeye bilir (ResourceNotFound) - tekrar cehd.
        $granted = $false
        foreach ($attempt in 1..6) {
            az role assignment create --assignee-object-id $myId --assignee-principal-type User --role 'Key Vault Secrets Officer' --scope $kvId --output none
            if ($LASTEXITCODE -eq 0) { $granted = $true; break }
            Write-Host "  Rol verilmedi (cehd $attempt/6) - 30 saniye sonra tekrar..." -ForegroundColor Yellow
            Start-Sleep -Seconds 30
        }
        if (-not $granted) { throw 'Rol verilmedi (Key Vault RBAC).' }
        Write-Host '  Rol verildi. RBAC-in tetbiqi 1-2 deqiqe ceke biler.'
        Start-Sleep -Seconds 60
    }
}

Write-Host '=== Avtomatik yaradilan acarlar ===' -ForegroundColor Cyan
if ($RotateJwtKey -or -not (Test-SecretExists 'JwtKey')) {
    Set-Secret 'JwtKey' (New-RandomKey 48)
} else {
    Write-Host '  JwtKey : movcuddur (rotasiya ucun -RotateJwtKey)'
}

Write-Host '=== Interaktiv secret-ler (deyerler ekranda gorunmur) ===' -ForegroundColor Cyan
$pgPlain = Get-Plain $PostgresPassword 'PostgreSQL admin parolu (provision zamani teyin etdiyiniz)'
$connectionString = "Host=$PostgresFqdn;Port=5432;Database=$DatabaseName;Username=$PostgresAdminUser;Password=$pgPlain;Ssl Mode=Require"
Set-Secret 'DbConnectionString' $connectionString
$pgPlain = $null
$connectionString = $null

$smtpPlain = Get-Plain $SmtpPassword 'SMTP parolu (email provayderinizin app-password-u)'
Set-Secret 'SmtpPassword' $smtpPlain
$smtpPlain = $null

$adminPlain = Get-Plain $SeedAdminPassword 'Ilkin admin parolu (min 8 simvol, boyuk/kicik herf + reqem)'
Set-Secret 'SeedAdminPassword' $adminPlain
$adminPlain = $null

if (-not $SkipGhcr) {
    $patPlain = Get-Plain $GhcrPat 'GHCR PAT (read:packages icazeli GitHub token; ACR istifade edirsinizse -SkipGhcr)'
    Set-Secret 'GhcrPat' $patPlain
    $patPlain = $null
}

Write-Host ''
Write-Host 'SECRET-LER YAZILDI.' -ForegroundColor Green
Write-Host 'QEYD: Container App-lar KV referansi ile isleyir - yeni deyerin gotutulmesi ucun revision restart lazimdir:' -ForegroundColor Yellow
Write-Host '  az containerapp revision restart -g <rg> -n <app> --revision <aktiv-revision>'
Write-Host 'NOVBETI ADDIM: provision.ps1 (InfraOnly olmadan), sonra scripts\azure\run-migration.ps1' -ForegroundColor Yellow
