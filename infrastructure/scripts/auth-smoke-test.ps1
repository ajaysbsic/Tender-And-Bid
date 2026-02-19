param(
    [string]$BaseUrl = "http://localhost:5000",
    [string]$TenantId = "tenant-dev",
    [string]$Email = "smoke.user@tabms.local",
    [string]$Password = "Smoke@12345"
)

$ErrorActionPreference = "Stop"

function Invoke-Api {
    param(
        [Parameter(Mandatory = $true)][string]$Method,
        [Parameter(Mandatory = $true)][string]$Url,
        [object]$Body,
        [hashtable]$Headers
    )

    $invokeParams = @{
        Method = $Method
        Uri = $Url
        ContentType = "application/json"
    }

    if ($Body) {
        $invokeParams.Body = ($Body | ConvertTo-Json -Depth 8)
    }

    if ($Headers) {
        $invokeParams.Headers = $Headers
    }

    return Invoke-RestMethod @invokeParams
}

Write-Host "[1/6] Registering user..."
$registerBody = @{
    email = $Email
    password = $Password
    confirmPassword = $Password
    firstName = "Smoke"
    lastName = "User"
    tenantId = $TenantId
}

try {
    $null = Invoke-Api -Method "POST" -Url "$BaseUrl/api/auth/register" -Body $registerBody
} catch {
    if ($_.Exception.Message -notmatch "409|Conflict|already") {
        throw
    }
}

Write-Host "[2/6] Logging in..."
$loginBody = @{
    email = $Email
    password = $Password
    tenantId = $TenantId
}
$loginResponse = Invoke-Api -Method "POST" -Url "$BaseUrl/api/auth/login" -Body $loginBody

if (-not $loginResponse.accessToken -or -not $loginResponse.refreshToken) {
    throw "Login failed: accessToken or refreshToken missing"
}

$accessToken = $loginResponse.accessToken
$refreshToken = $loginResponse.refreshToken
$authHeaders = @{ Authorization = "Bearer $accessToken" }

Write-Host "[3/6] Refreshing token..."
$refreshBody = @{ refreshToken = $refreshToken; tenantId = $TenantId }
$refreshResponse = Invoke-Api -Method "POST" -Url "$BaseUrl/api/auth/refresh" -Body $refreshBody
if (-not $refreshResponse.accessToken -or -not $refreshResponse.refreshToken) {
    throw "Refresh failed: missing new tokens"
}

$newRefreshToken = $refreshResponse.refreshToken
$newAccessToken = $refreshResponse.accessToken
$newAuthHeaders = @{ Authorization = "Bearer $newAccessToken" }

Write-Host "[4/6] Calling logout (single session revoke)..."
$logoutBody = @{ refreshToken = $newRefreshToken; revokeAllSessions = $false }
$null = Invoke-Api -Method "POST" -Url "$BaseUrl/api/auth/logout" -Body $logoutBody -Headers $newAuthHeaders

Write-Host "[5/6] Verifying revoked refresh token cannot be reused..."
$replayBlocked = $false
try {
    $null = Invoke-Api -Method "POST" -Url "$BaseUrl/api/auth/refresh" -Body @{ refreshToken = $newRefreshToken; tenantId = $TenantId }
} catch {
    $replayBlocked = $true
}

if (-not $replayBlocked) {
    throw "Expected refresh token replay to fail after logout, but it succeeded"
}

Write-Host "[6/6] PASS: auth smoke test completed successfully."
