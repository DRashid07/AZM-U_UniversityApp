[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$ResourceGroup,
    # Kicik herfle, mes. ghcr.io/drashid07
    [Parameter(Mandatory = $true)][string]$ImagePrefix,
    [string]$Tag,
    [string]$ApiAppName = 'azmiu-api',
    [string]$WebAppName = 'azmiu-web',
    [string]$MigrateJobName = 'azmiu-migrate',
    [switch]$SkipBuild,
    [int]$RevisionTimeoutSeconds = 600
)

$ErrorActionPreference = 'Stop'
$env:PYTHONIOENCODING = 'utf-8'
$env:PYTHONUTF8 = '1'

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$scriptDir = $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($Tag)) {
    $Tag = (git -C $repoRoot rev-parse --short HEAD)
    if ($LASTEXITCODE -ne 0) { throw 'Tag verilmedi ve git sha alina bilmedi. -Tag ile teyin edin.' }
    if (-not [string]::IsNullOrWhiteSpace((git -C $repoRoot status --porcelain))) {
        $Tag = "$Tag-dirty-$(Get-Date -Format 'yyyyMMddHHmmss')"
        Write-Host "  Commit olunmamis deyisiklikler var - tag: $Tag" -ForegroundColor Yellow
    }
}

$ImagePrefix = $ImagePrefix.TrimEnd('/').ToLowerInvariant()
$apiRepo = "$ImagePrefix/azmiu-api"
$webRepo = "$ImagePrefix/azmiu-web"

function Invoke-Native([string]$what, [scriptblock]$block) {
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
    return $output
}

function Get-Digest([string]$repo, [string]$tag) {
    $image = "${repo}:${tag}"
    $output = Invoke-Native "Digest oxunmasi ($image)" { docker inspect --format "{{index .RepoDigests 0}}" $image }
    $ref = ($output | Where-Object { $_ -is [string] -and $_ -match '@sha256:' } | Select-Object -First 1)
    if ([string]::IsNullOrWhiteSpace($ref)) { throw "Digest tapilmadi: $image (image push olunub?)" }
    return $ref.Trim()
}

function Get-Revision([string]$appName) {
    $raw = az containerapp revision list `
        --resource-group $ResourceGroup --name $appName `
        --query 'sort_by([?properties.active], &properties.createdTime)[-1].{name:name, image:properties.template.containers[0].image, state:properties.runningState, health:properties.healthState}' `
        --output json --only-show-errors
    if ([string]::IsNullOrWhiteSpace($raw)) { return $null }
    try { return $raw | ConvertFrom-Json } catch { return $null }
}

# Xarici ingress-de /health/startup sorgulanir; daxili (API) ucun revision veziyyeti yoxlanilir,
# Web -> API elaqesi ise smoke testde ana sehife ile yoxlanilir.
function Assert-RevisionHealthy([string]$appName, [string]$expectedImage) {
    Write-Host "  Yeni revision yoxlanilir: $appName" -ForegroundColor Gray
    $deadline = (Get-Date).AddSeconds($RevisionTimeoutSeconds)

    while ((Get-Date) -lt $deadline) {
        $revision = Get-Revision $appName
        if ($null -ne $revision) {
            Write-Host ("    {0}: {1} / {2}" -f $revision.name, $revision.state, $revision.health)
            if ($revision.state -eq 'Failed') {
                throw "$appName revision Failed. Loglar: az containerapp logs show -g $ResourceGroup -n $appName --type system"
            }
            if ($revision.image -eq $expectedImage -and $revision.state -in @('Running', 'ScaledToZero', 'Activating')) { break }
        }
        Start-Sleep -Seconds 10
    }

    $ingress = az containerapp show -g $ResourceGroup -n $appName `
        --query '{fqdn:properties.configuration.ingress.fqdn, external:properties.configuration.ingress.external}' -o json --only-show-errors | ConvertFrom-Json
    if (-not $ingress.external) {
        Write-Host "    Daxili ingress - xarici health sorgusu atlanir." -ForegroundColor Gray
        return
    }

    Write-Host "    /health/startup sorgusu (soyuq start ola biler): https://$($ingress.fqdn)" -ForegroundColor Gray
    $lastError = 'cavab yoxdur'
    while ((Get-Date) -lt $deadline) {
        try {
            $response = Invoke-WebRequest -Uri "https://$($ingress.fqdn)/health/startup" -UseBasicParsing -TimeoutSec 120
            if ([int]$response.StatusCode -eq 200) {
                Write-Host "    /health/startup -> 200" -ForegroundColor Green
                return
            }
            $lastError = "status $([int]$response.StatusCode)"
        } catch {
            $lastError = $_.Exception.Message
            if ($null -ne $_.Exception.Response) {
                $lastError = "status $([int]$_.Exception.Response.StatusCode)"
            }
        }
        Write-Host "    hele hazir deyil: $lastError"
        Start-Sleep -Seconds 15
    }

    throw "$appName /health/startup $RevisionTimeoutSeconds saniyede 200 vermedi (son: $lastError)."
}

Write-Host '=== AZMIU deploy (migration -> API -> Web) ===' -ForegroundColor Cyan
Write-Host "  Resource group : $ResourceGroup"
Write-Host "  Tag            : $Tag"
Write-Host ''

# --- 1. Build + push -------------------------------------------------------
if (-not $SkipBuild) {
    Write-Host '--- 1/5 Image build + push ---' -ForegroundColor Cyan
    $apiDockerfile = Join-Path $repoRoot 'src/Azmiu.Api/Dockerfile'
    $webDockerfile = Join-Path $repoRoot 'src/Azmiu.Web/Dockerfile'
    Invoke-Native 'API image build' { docker build -f $apiDockerfile -t "${apiRepo}:${Tag}" $repoRoot } | Out-Null
    Invoke-Native 'Web image build' { docker build -f $webDockerfile -t "${webRepo}:${Tag}" $repoRoot } | Out-Null
    Invoke-Native 'API image push' { docker push "${apiRepo}:${Tag}" } | Out-Null
    Invoke-Native 'Web image push' { docker push "${webRepo}:${Tag}" } | Out-Null
} else {
    Write-Host '--- 1/5 Build atlandi (-SkipBuild) ---' -ForegroundColor Yellow
}

$apiDigest = Get-Digest $apiRepo $Tag
$webDigest = Get-Digest $webRepo $Tag
Write-Host "  API: $apiDigest"
Write-Host "  Web: $webDigest"
Write-Host ''

# --- 2. Migration ----------------------------------------------------------
Write-Host '--- 2/5 Migrate job (yeni image ile) ---' -ForegroundColor Cyan
try {
    & (Join-Path $scriptDir 'run-migration.ps1') -ResourceGroup $ResourceGroup -JobName $MigrateJobName -Image $apiDigest
} catch {
    throw "Migration ugursuz - app-lar YENILENMEDI. Sebeb: $($_.Exception.Message)"
}
Write-Host ''

# --- 3. API ----------------------------------------------------------------
Write-Host '--- 3/5 API deploy ---' -ForegroundColor Cyan
Invoke-Native 'API update' { az containerapp update --resource-group $ResourceGroup --name $ApiAppName --image $apiDigest --output none } | Out-Null
Assert-RevisionHealthy $ApiAppName $apiDigest
Write-Host ''

# --- 4. Web ----------------------------------------------------------------
Write-Host '--- 4/5 Web deploy ---' -ForegroundColor Cyan
Invoke-Native 'Web update' { az containerapp update --resource-group $ResourceGroup --name $WebAppName --image $webDigest --output none } | Out-Null
Assert-RevisionHealthy $WebAppName $webDigest
Write-Host ''

# --- 5. Smoke test ---------------------------------------------------------
$webFqdn = "$(az containerapp show -g $ResourceGroup -n $WebAppName --query 'properties.configuration.ingress.fqdn' -o tsv --only-show-errors)".Trim()
$apiIngress = az containerapp show -g $ResourceGroup -n $ApiAppName --query '{fqdn:properties.configuration.ingress.fqdn, external:properties.configuration.ingress.external}' -o json --only-show-errors | ConvertFrom-Json
$apiFqdn = if ($apiIngress.external) { $apiIngress.fqdn } else { '' }

Write-Host '--- 5/5 Smoke test ---' -ForegroundColor Cyan
& (Join-Path $scriptDir 'smoke-test.ps1') -WebFqdn $webFqdn -ApiFqdn $apiFqdn
if ($LASTEXITCODE -ne 0) { throw 'Smoke test ugursuz.' }

Write-Host ''
Write-Host "DEPLOY BITDI - tag: $Tag - https://$webFqdn" -ForegroundColor Green
Write-Host "Geri qayitmaq: .\scripts\azure\rollback.ps1 -ResourceGroup $ResourceGroup -AppName $WebAppName" -ForegroundColor Gray
