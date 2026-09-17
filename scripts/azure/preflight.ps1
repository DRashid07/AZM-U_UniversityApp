[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Location,
    [string]$PostgresSku = 'Standard_B1ms'
)

$ErrorActionPreference = 'Stop'
$env:PYTHONIOENCODING = 'utf-8'
$env:PYTHONUTF8 = '1'

function Assert-Command($name, $hint) {
    if ($null -eq (Get-Command $name -ErrorAction SilentlyContinue)) {
        throw "$name tapilmadi. $hint"
    }
}

Write-Host '=== 1/6 Azure CLI yoxlanilir ===' -ForegroundColor Cyan
Assert-Command az 'https://aka.ms/installazurecliwindows unvanindan qurasdirin.'
az version --output none
if ($LASTEXITCODE -ne 0) { throw 'az CLI iseleq deyil.' }

Write-Host '=== 2/6 Login ve subscription ===' -ForegroundColor Cyan
$accountJson = az account show --output json --only-show-errors
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace("$accountJson")) {
    throw "Login olunmayib. Evvelce 'az login' isledin."
}
$account = "$accountJson" | ConvertFrom-Json
Write-Host ("Subscription: {0} ({1})" -f $account.name, $account.id)
if ($account.name -notmatch 'Student') {
    Write-Warning 'Subscription adinda "Student" gorunmur - Azure for Students secildiyinden emin olun: az account set --subscription "Azure for Students"'
}

Write-Host '=== 3/6 Bicep ===' -ForegroundColor Cyan
az bicep install --only-show-errors
az bicep version
if ($LASTEXITCODE -ne 0) { throw 'Bicep qurasdirila bilmedi.' }

Write-Host '=== 4/6 Resource provider-ler qeydiyyatdan kecirilir ===' -ForegroundColor Cyan
$providers = @(
    'Microsoft.App', 'Microsoft.ContainerRegistry', 'Microsoft.DBforPostgreSQL',
    'Microsoft.Storage', 'Microsoft.KeyVault', 'Microsoft.OperationalInsights',
    'Microsoft.Insights', 'Microsoft.Network', 'Microsoft.ManagedIdentity'
)
foreach ($provider in $providers) {
    $state = az provider show --namespace $provider --query registrationState --output tsv --only-show-errors
    if ($state -ne 'Registered') {
        Write-Host "  $provider qeydiyyatdan kecirilir..."
        az provider register --namespace $provider --wait --only-show-errors
        if ($LASTEXITCODE -ne 0) { throw "$provider qeydiyyati alinmadi." }
    } else {
        Write-Host "  $provider : Registered"
    }
}

Write-Host "=== 5/6 PostgreSQL $PostgresSku movcudlugu ($Location) ===" -ForegroundColor Cyan
$skus = az postgres flexible-server list-skus --location $Location --output json --only-show-errors | ConvertFrom-Json
$found = $false
foreach ($tier in $skus) {
    foreach ($sku in $tier.supportedServerSkus) {
        if ($sku.name -eq $PostgresSku) { $found = $true }
    }
    if ($null -ne $tier.supportedFlexibleServerEditions) {
        foreach ($edition in $tier.supportedFlexibleServerEditions) {
            foreach ($sku in $edition.supportedServerSkus) {
                if ($sku.name -eq $PostgresSku) { $found = $true }
            }
        }
    }
}
if (-not $found) {
    $raw = $skus | ConvertTo-Json -Depth 10
    if ($raw -match [regex]::Escape($PostgresSku)) { $found = $true }
}
if (-not $found) {
    throw "$PostgresSku bu regionda ve subscription-da elcatan deyil. Basqa region secin (mes. northeurope, germanywestcentral) ve ya kvota sorgusu acin."
}
Write-Host "  $PostgresSku : movcuddur"

Write-Host '=== 6/6 Container Apps regionu ===' -ForegroundColor Cyan
$locations = az provider show --namespace Microsoft.App --query "resourceTypes[?resourceType=='managedEnvironments'].locations[]" --output json --only-show-errors | ConvertFrom-Json
$normalized = @()
foreach ($l in $locations) { $normalized += ($l -replace '\s', '').ToLowerInvariant() }
if ($normalized -notcontains ($Location -replace '\s', '').ToLowerInvariant()) {
    throw "Container Apps '$Location' regionunda elcatan deyil. Movcud regionlar: $($locations -join ', ')"
}
Write-Host "  Container Apps : movcuddur"

Write-Host ''
Write-Host 'PREFLIGHT UGURLA KECDI - provision.ps1 isledile biler.' -ForegroundColor Green
