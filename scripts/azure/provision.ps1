[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$ResourceGroup,
    [Parameter(Mandatory = $true)][string]$Location,
    [Parameter(Mandatory = $true)][string]$ParamFile,
    # Verilmezse interaktiv sorusulur.
    [SecureString]$PostgresPassword,
    [switch]$SkipWhatIf,
    [switch]$InfraOnly
)

$ErrorActionPreference = 'Stop'
$env:PYTHONIOENCODING = 'utf-8'
$env:PYTHONUTF8 = '1'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch {}
$infraDir = Join-Path $PSScriptRoot '..\..\infra'
$mainBicep = Join-Path $infraDir 'main.bicep'

if (-not (Test-Path $mainBicep)) { throw "main.bicep tapilmadi: $mainBicep" }
if (-not (Test-Path $ParamFile)) { throw "Param fayli tapilmadi: $ParamFile. infra/student.bicepparam.example faylini kopyalayib doldurun." }

Write-Host '=== Bicep build (sintaksis yoxlamasi) ===' -ForegroundColor Cyan
$bicepExe = Join-Path $env:USERPROFILE '.azure\bin\bicep.exe'
if (-not (Test-Path $bicepExe)) {
    az bicep install --only-show-errors
    if (-not (Test-Path $bicepExe)) { throw 'bicep.exe tapilmadi.' }
}
& $bicepExe build $mainBicep --stdout > $null
if ($LASTEXITCODE -ne 0) { throw 'Bicep build ugursuz oldu.' }

Write-Host '=== Resource group ===' -ForegroundColor Cyan
az group create --name $ResourceGroup --location $Location --tags project=azmiu managedBy=bicep --output none
if ($LASTEXITCODE -ne 0) { throw 'Resource group yaradila bilmedi.' }

if ($null -eq $PostgresPassword) {
    $PostgresPassword = Read-Host 'PostgreSQL admin parolu (min 12 simvol, boyuk/kicik herf + reqem)' -AsSecureString
}
$pgPlain = [Runtime.InteropServices.Marshal]::PtrToStringAuto(
    [Runtime.InteropServices.Marshal]::SecureStringToBSTR($PostgresPassword))
if ($pgPlain.Length -lt 12) { throw 'Parol minimum 12 simvol olmalidir.' }
$env:AZMIU_PG_PASSWORD = $pgPlain
$pgPlain = $null

$deployAppsValue = if ($InfraOnly) { 'false' } else { 'true' }

try {
    if (-not $SkipWhatIf) {
        Write-Host '=== What-if (planlasdirilan deyisiklikler) ===' -ForegroundColor Cyan
        az deployment group what-if `
            --resource-group $ResourceGroup `
            --template-file $mainBicep `
            --parameters $ParamFile `
            --parameters deployApps=$deployAppsValue
        if ($LASTEXITCODE -ne 0) { throw 'What-if ugursuz oldu.' }

        $answer = Read-Host 'Davam edilsin? (yes/no)'
        if ($answer -ne 'yes') {
            Write-Host 'Legv edildi.'
            return
        }
    }

    Write-Host '=== Deploy ===' -ForegroundColor Cyan
    $deployment = az deployment group create `
        --resource-group $ResourceGroup `
        --name "azmiu-$(Get-Date -Format 'yyyyMMdd-HHmmss')" `
        --template-file $mainBicep `
        --parameters $ParamFile `
        --parameters deployApps=$deployAppsValue `
        --output json --only-show-errors | ConvertFrom-Json
}
finally {
    $env:AZMIU_PG_PASSWORD = $null
}
if ($LASTEXITCODE -ne 0 -or $null -eq $deployment) { throw 'Deployment ugursuz oldu.' }

$outputs = $deployment.properties.outputs
Write-Host ''
Write-Host 'DEPLOYMENT UGURLA BITDI' -ForegroundColor Green
Write-Host ("  Key Vault     : {0}" -f $outputs.keyVaultName.value)
Write-Host ("  Storage       : {0}" -f $outputs.storageAccountName.value)
Write-Host ("  PostgreSQL    : {0}" -f $outputs.postgresFqdn.value)
if ($InfraOnly) {
    Write-Host ''
    Write-Host 'NOVBETI ADDIM (1): scripts\azure\set-secrets.ps1 isledin (Key Vault secret-leri).' -ForegroundColor Yellow
    Write-Host 'NOVBETI ADDIM (2): provision.ps1-i InfraOnly OLMADAN tekrar isledin (app-lar yaranacaq).' -ForegroundColor Yellow
} else {
    Write-Host ("  Web FQDN      : {0}" -f $outputs.webFqdn.value)
    Write-Host ("  API FQDN      : {0}" -f $outputs.apiFqdn.value)
    Write-Host ("  Migrate job   : {0}" -f $outputs.migrateJobName.value)
    Write-Host ''
    Write-Host 'NOVBETI ADDIM: scripts\azure\run-migration.ps1' -ForegroundColor Yellow
}
