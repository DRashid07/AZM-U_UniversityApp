[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$ResourceGroup,
    [string]$JobName = 'azmiu-migrate',
    [string]$Image,
    [int]$TimeoutSeconds = 600
)

$ErrorActionPreference = 'Stop'
$env:PYTHONIOENCODING = 'utf-8'
$env:PYTHONUTF8 = '1'

function Invoke-Az([string]$what, [scriptblock]$block) {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $output = & $block 2>&1
        $code = $LASTEXITCODE
    } finally {
        $ErrorActionPreference = $previous
    }
    if ($code -ne 0) {
        $output | ForEach-Object { Write-Host "    $_" -ForegroundColor DarkGray }
        throw "$what ugursuz (exit $code)."
    }
    return ($output | Where-Object { $_ -isnot [System.Management.Automation.ErrorRecord] })
}

Write-Host "=== Migrate job baslarilir: $JobName ===" -ForegroundColor Cyan

function Set-JobImage([string]$image) {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $output = & { az containerapp job update --resource-group $ResourceGroup --name $JobName --image $image --output none } 2>&1
        $code = $LASTEXITCODE
    } finally {
        $ErrorActionPreference = $previous
    }
    if ($code -eq 0) { return }

    # Azure for Students abuneliyinde region siyaseti butov PUT-u redd ede bilir (RequestDisallowedByAzure).
    # O halda yalniz template PATCH olunur - env, secret ve args oldugu kimi qalir.
    if ("$output" -notmatch 'RequestDisallowedByAzure') {
        $output | ForEach-Object { Write-Host "    $_" -ForegroundColor DarkGray }
        throw "Job image yenilenmesi ugursuz (exit $code)."
    }

    Write-Host '  Siyaset update-i redd etdi - ARM PATCH ile yalniz image yenilenir.' -ForegroundColor Yellow
    $job = az containerapp job show --resource-group $ResourceGroup --name $JobName --output json --only-show-errors | ConvertFrom-Json
    foreach ($container in $job.properties.template.containers) { $container.image = $image }
    $body = @{ properties = @{ template = $job.properties.template } } | ConvertTo-Json -Depth 30 -Compress

    $tmp = [IO.Path]::GetTempFileName()
    try {
        [IO.File]::WriteAllText($tmp, $body, (New-Object Text.UTF8Encoding($false)))
        az rest --method patch --uri "$($job.id)?api-version=2024-10-02-preview" --headers 'Content-Type=application/json' --body "@$tmp" --output none
        if ($LASTEXITCODE -ne 0) { throw 'Job image PATCH ile de yenilenmedi.' }
    } finally {
        Remove-Item $tmp -Force -ErrorAction SilentlyContinue
    }
}

if (-not [string]::IsNullOrWhiteSpace($Image)) {
    Write-Host "  Job image yenilenir: $Image"
    Set-JobImage $Image
} else {
    $current = "$(az containerapp job show --resource-group $ResourceGroup --name $JobName --query 'properties.template.containers[0].image' --output tsv --only-show-errors)".Trim()
    Write-Host "  Job movcud image ile islenir: $current" -ForegroundColor Yellow
    Write-Host "  DIQQET: yeni migration bu image-de yoxdursa tetbiq olunmayacaq. Yeni deploy ucun -Image verin." -ForegroundColor Yellow
}

$startOutput = Invoke-Az 'Job baslarilmasi' { az containerapp job start --resource-group $ResourceGroup --name $JobName --output json }
$executionName = $null
$startJson = ($startOutput | Out-String).Trim()
if (-not [string]::IsNullOrWhiteSpace($startJson)) {
    try { $executionName = ($startJson | ConvertFrom-Json).name } catch { $executionName = $null }
}
if ([string]::IsNullOrWhiteSpace($executionName)) { throw 'Job execution adi alina bilmedi.' }
Write-Host "  Execution: $executionName"

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$status = 'Unknown'
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 10
    # Trim: PowerShell 5.1-de tsv cavabinin sonunda CR qalir ve muqayise hemise ugursuz olur.
    $status = "$(az containerapp job execution show `
        --resource-group $ResourceGroup --name $JobName --job-execution-name $executionName `
        --query 'properties.status' --output tsv --only-show-errors)".Trim()
    Write-Host "  Status: $status"
    if ($status -in @('Succeeded', 'Failed', 'Stopped')) { break }
}

if ($status -ne 'Succeeded') {
    Write-Host ''
    Write-Host 'Job loglarina baxin:' -ForegroundColor Yellow
    Write-Host "  az containerapp job logs show -g $ResourceGroup -n $JobName --container migrate --execution $executionName"
    throw "Migrate job ugursuz oldu ve ya vaxt asildi (status: $status)."
}

Write-Host ''
Write-Host 'MIGRATION UGURLA BITDI (miqrasiya + rollar + admin - SeedAdmin secret-i teyin olunubsa).' -ForegroundColor Green
Write-Host 'TEHLUKESIZLIK: ilk girisden sonra admin parolunu deyisin (sifreni unutdum axini).' -ForegroundColor Yellow
Write-Host 'SeedAdminPassword secret-ini SILMEYIN (migrate job ona istinad edir, novbeti deploy dayanar) -' -ForegroundColor Yellow
Write-Host 'movcud admin-in parolu ondan oxunmur, ona gore tesadufi deyerle evez edin:'
Write-Host '  .\scripts\azure\set-secrets.ps1 ... (ve ya az keyvault secret set --name SeedAdminPassword --value <tesadufi>)'
