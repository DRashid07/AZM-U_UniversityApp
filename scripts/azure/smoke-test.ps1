[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$WebFqdn,
    # API daxili ingress-dedirse (defolt) xaricden yoxlanilmir - Web sehifesi API-den gelen melumatla yoxlanilir.
    [string]$ApiFqdn
)

$ErrorActionPreference = 'Stop'
$failures = @()
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

# Invoke-WebRequest (PS 5.1) yonlendirmeni "MaximumRedirection 0" ile xeta kimi atir ve status kodu itir -
# ona gore HttpWebRequest: 3xx, 4xx ve 2xx eyni cur oxunur.
function Invoke-Get([string]$url) {
    $request = [System.Net.HttpWebRequest]::Create($url)
    $request.AllowAutoRedirect = $false
    $request.Timeout = 120000
    $request.ReadWriteTimeout = 120000
    $request.UserAgent = 'azmiu-smoke-test'
    try {
        $response = $request.GetResponse()
    } catch [System.Net.WebException] {
        $response = $_.Exception.Response
        if ($null -eq $response) {
            return @{ Code = 0; Body = $_.Exception.Message; Headers = @{} }
        }
    }

    $code = [int]$response.StatusCode
    $body = ''
    try {
        $reader = New-Object IO.StreamReader($response.GetResponseStream())
        $body = $reader.ReadToEnd()
        $reader.Close()
    } catch {
    }
    $headers = @{}
    foreach ($key in $response.Headers.AllKeys) { $headers[$key] = $response.Headers[$key] }
    $response.Close()

    return @{ Code = $code; Body = $body; Headers = $headers }
}

function Test-Endpoint([string]$name, [string]$url, [int[]]$expected) {
    $result = Invoke-Get $url
    if ($expected -contains $result.Code) {
        Write-Host ("  [OK]   {0} -> {1}" -f $name, $result.Code) -ForegroundColor Green
    } else {
        $script:failures += "$name : gozlenilen $($expected -join '/'), alinan $($result.Code)"
        Write-Host ("  [FAIL] {0} -> {1} (gozlenilen: {2})" -f $name, $result.Code, ($expected -join '/')) -ForegroundColor Red
    }
    return $result
}

if (-not [string]::IsNullOrWhiteSpace($ApiFqdn)) {
    Write-Host '=== API smoke ===' -ForegroundColor Cyan
    Test-Endpoint 'API /health/live' "https://$ApiFqdn/health/live" @(200) | Out-Null
    Test-Endpoint 'API /health/ready' "https://$ApiFqdn/health/ready" @(200) | Out-Null
    Test-Endpoint 'API /health/startup' "https://$ApiFqdn/health/startup" @(200) | Out-Null
    Test-Endpoint 'API /scalar (prod-da bagli olmali)' "https://$ApiFqdn/scalar" @(404) | Out-Null
    Test-Endpoint 'API /openapi/v1.json (prod-da bagli olmali)' "https://$ApiFqdn/openapi/v1.json" @(404) | Out-Null
    Test-Endpoint 'API fakulteler' "https://$ApiFqdn/api/academic/faculties" @(200) | Out-Null
}

Write-Host '=== Web smoke ===' -ForegroundColor Cyan
Test-Endpoint 'Web /health/live' "https://$WebFqdn/health/live" @(200) | Out-Null
Test-Endpoint 'Web /health/ready (token store)' "https://$WebFqdn/health/ready" @(200) | Out-Null
Test-Endpoint 'Web /health/startup' "https://$WebFqdn/health/startup" @(200) | Out-Null

# API soyuq start ede biler (min replica 0) - sehife ilk defe gec gele biler.
$homePage = Test-Endpoint 'Web ana sehife' "https://$WebFqdn/" @(200)
if ($homePage.Code -eq 200) {
    if ($homePage.Body -match 'az-week' -and $homePage.Body -notmatch 'plug-circle-exclamation') {
        Write-Host '  [OK]   Web -> API elaqesi (hefte melumati geldi)' -ForegroundColor Green
    } else {
        $failures += 'Web -> API: ana sehifede hefte melumati yoxdur (API elcatan deyil?)'
        Write-Host '  [FAIL] Web -> API: hefte melumati yoxdur' -ForegroundColor Red
    }
}

$login = Test-Endpoint 'Web /login' "https://$WebFqdn/login" @(200)
if ($login.Code -eq 200) {
    $csp = "$($login.Headers['Content-Security-Policy'])"
    if ($csp -match "script-src 'self' 'nonce-") {
        Write-Host '  [OK]   CSP nonce basligi' -ForegroundColor Green
    } else {
        $failures += 'CSP basligi yoxdur ve ya nonce-suzdur'
        Write-Host '  [FAIL] CSP basligi' -ForegroundColor Red
    }
}

Test-Endpoint 'Web /login-2fa' "https://$WebFqdn/login-2fa" @(200) | Out-Null
Test-Endpoint 'Web /security (anonim -> login)' "https://$WebFqdn/security" @(302) | Out-Null
Test-Endpoint 'Web /cloud (anonim -> login)' "https://$WebFqdn/cloud" @(302) | Out-Null
Test-Endpoint 'Web /admin (anonim 404 olmali)' "https://$WebFqdn/admin" @(404) | Out-Null
Test-Endpoint 'Web /favicon.svg' "https://$WebFqdn/favicon.svg" @(200) | Out-Null

Write-Host ''
if ($failures.Count -gt 0) {
    Write-Host "SMOKE TEST UGURSUZ ($($failures.Count) problem):" -ForegroundColor Red
    $failures | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}
Write-Host 'SMOKE TEST UGURLA KECDI.' -ForegroundColor Green
