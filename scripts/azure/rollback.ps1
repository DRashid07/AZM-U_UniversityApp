[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$ResourceGroup,
    [Parameter(Mandatory = $true)][string]$AppName,
    [string]$TargetImage
)

$ErrorActionPreference = 'Stop'
$env:PYTHONIOENCODING = 'utf-8'
$env:PYTHONUTF8 = '1'

if ([string]::IsNullOrWhiteSpace($TargetImage)) {
    Write-Host "=== $AppName revision tarixcesi ===" -ForegroundColor Cyan
    $revisions = az containerapp revision list `
        --resource-group $ResourceGroup --name $AppName `
        --query '[].{name:name, active:properties.active, created:properties.createdTime, image:properties.template.containers[0].image}' `
        --output json | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0) { throw 'Revision siyahisi alina bilmedi.' }

    $sorted = $revisions | Sort-Object created -Descending
    $sorted | Format-Table name, active, created, image -AutoSize | Out-String | Write-Host

    if ($sorted.Count -lt 2) { throw 'Geri qayitmaq ucun evvelki revision yoxdur.' }
    $TargetImage = $sorted[1].image
    $answer = Read-Host "Evvelki image-e qayidilsin? $TargetImage (yes/no)"
    if ($answer -ne 'yes') {
        Write-Host 'Legv edildi.'
        return
    }
}

Write-Host "=== $AppName -> $TargetImage ===" -ForegroundColor Cyan
az containerapp update --resource-group $ResourceGroup --name $AppName --image $TargetImage --output none
if ($LASTEXITCODE -ne 0) { throw 'Rollback ugursuz oldu.' }

Write-Host 'ROLLBACK TAMAMLANDI. Smoke test isledin:' -ForegroundColor Green
Write-Host '  scripts\azure\smoke-test.ps1 -WebFqdn <web> -ApiFqdn <api>'
Write-Host 'QEYD: DB migration-lari geri qayitmir - evvelki image yeni sxemle uyusmursa,' -ForegroundColor Yellow
Write-Host 'once migration-larin geri-uyumlulugunu yoxlayin (additive migration strategiyasi).'
