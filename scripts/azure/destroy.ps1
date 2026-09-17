[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$ResourceGroup
)

$ErrorActionPreference = 'Stop'
$env:PYTHONIOENCODING = 'utf-8'
$env:PYTHONUTF8 = '1'

Write-Host 'XEBERDARLIQ: Bu emeliyyat butun resurslari SILIR:' -ForegroundColor Red
Write-Host '  - PostgreSQL (BUTUN MELUMAT BAZASI)' -ForegroundColor Red
Write-Host '  - Storage (Data Protection acarlari)' -ForegroundColor Red
Write-Host '  - Key Vault, Container Apps, loglar' -ForegroundColor Red
Write-Host ''
Write-Host 'Silmeden evvel backup goturun:' -ForegroundColor Yellow
Write-Host '  pg_dump: docs/AZURE_DEPLOYMENT.md'
Write-Host '  (media fayli yoxdur - yalniz baza)'
Write-Host ''

$confirm1 = Read-Host "Davam etmek ucun resource group adini yazin ($ResourceGroup)"
if ($confirm1 -ne $ResourceGroup) {
    Write-Host 'Legv edildi.'
    return
}
$confirm2 = Read-Host 'Son tesdiq - DELETE yazin'
if ($confirm2 -ne 'DELETE') {
    Write-Host 'Legv edildi.'
    return
}

$kvName = "$(az keyvault list --resource-group $ResourceGroup --query '[0].name' --output tsv --only-show-errors)".Trim()

Write-Host '=== Resource group silinir (bir nece deqiqe ceke biler) ===' -ForegroundColor Cyan
az group delete --name $ResourceGroup --yes
if ($LASTEXITCODE -ne 0) { throw 'Silme ugursuz oldu.' }

Write-Host 'SILINDI.' -ForegroundColor Green
if (-not [string]::IsNullOrWhiteSpace($kvName)) {
    Write-Host "QEYD: Key Vault ($kvName) purge-protection ile qorunur - adi 30-90 gun 'soft-deleted' veziyyetde qalir" -ForegroundColor Yellow
    Write-Host 've bu muddetde eyni adla yeni vault yaradila bilmez. Yeni qurulusda basqa baseName istifade edin.'
}
