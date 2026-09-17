[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$ResourceGroup,
    [Parameter(Mandatory = $true)][ValidateSet('stop', 'start')][string]$Action,
    [string]$ApiApp = 'azmiu-api',
    [string]$WebApp = 'azmiu-web',
    [string]$PostgresServer
)

$ErrorActionPreference = 'Stop'
$env:PYTHONIOENCODING = 'utf-8'
$env:PYTHONUTF8 = '1'

if ([string]::IsNullOrWhiteSpace($PostgresServer)) {
    $PostgresServer = "$(az postgres flexible-server list --resource-group $ResourceGroup --query '[0].name' --output tsv)".Trim()
}

if ($Action -eq 'stop') {
    Write-Host '=== Tetbiqler dayandirilir (ingress qapanir, replica 0) ===' -ForegroundColor Cyan
    az containerapp update -g $ResourceGroup -n $ApiApp --min-replicas 0 --max-replicas 1 --output none
    az containerapp update -g $ResourceGroup -n $WebApp --min-replicas 0 --max-replicas 1 --output none
    Write-Host '=== PostgreSQL dayandirilir ===' -ForegroundColor Cyan
    az postgres flexible-server stop -g $ResourceGroup -n $PostgresServer --output none
    Write-Host 'DAYANDIRILDI. QEYD: Azure PostgreSQL-i 7 gunden sonra avtomatik yeniden baslarir.' -ForegroundColor Yellow
} else {
    Write-Host '=== PostgreSQL baslarilir ===' -ForegroundColor Cyan
    az postgres flexible-server start -g $ResourceGroup -n $PostgresServer --output none
    Write-Host '=== Tetbiqler aktivlesdirilir ===' -ForegroundColor Cyan
    az containerapp update -g $ResourceGroup -n $ApiApp --min-replicas 0 --max-replicas 1 --output none
    az containerapp update -g $ResourceGroup -n $WebApp --min-replicas 0 --max-replicas 1 --output none
    Write-Host 'BASLARILDI. Ilk sorgu cold-start sebebiyle 10-30 saniye ceke biler.' -ForegroundColor Green
}
