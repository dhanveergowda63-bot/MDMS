<#
.SYNOPSIS
  Security checks for the MDMS API: JWT (missing, malformed, tampered, alg=none, expired) -> 401,
  wrong role -> 403, zone admin reaching into another zone -> 404, customer reaching another
  customer's data -> 404, deactivated user cannot log in.

.DESCRIPTION
  Run it ONLY against an API that uses a throwaway local database (see README, "Security checks").
  It refuses any API that is not on localhost. It changes no data: every write it tries is one the
  API must refuse. Test ids (another zone's meter, another customer's bill …) are looked up with the
  enterprise account, so it works on any seeded database.

  The expired token is signed with your local Jwt__SigningKey (from the environment or the repo's .env),
  so it is a real, correctly signed token whose only fault is its expiry time.

.EXAMPLE
  ./scripts/security-check.ps1 -Password '<seed password of the test database>'
#>
param(
    [string] $Api = "http://localhost:5299",
    [Parameter(Mandatory = $true)] [string] $Password,
    [string] $EnterpriseEmail = "divya.kapoor1@example.com",
    [string] $ZoneAdminEmail = "chatur.acharya2@example.com",   # zone 1
    [string] $CustomerEmail = "achyut.talwar8@example.com",     # zone 1
    [string] $OtherCustomerEmail = "anshula.panickergandhi9@example.com"
)

$ErrorActionPreference = "Stop"
$uri = [Uri]$Api
if ($uri.Host -notin @("localhost", "127.0.0.1", "::1")) {
    throw "Refusing to test $Api : run the checks only against a local API with a throwaway database."
}
$base = $Api.TrimEnd("/") + "/api/v1"
$results = New-Object System.Collections.Generic.List[object]

function Invoke-Api([string] $Method, [string] $Path, [string] $Token, $Body) {
    $headers = @{}
    if ($Token) { $headers["Authorization"] = "Bearer $Token" }
    $p = @{ Uri = "$base$Path"; Method = $Method; Headers = $headers; UseBasicParsing = $true }
    if ($Body -is [string]) { $p["Body"] = $Body; $p["ContentType"] = "multipart/form-data; boundary=mdms" }  # an upload
    elseif ($null -ne $Body) { $p["Body"] = ($Body | ConvertTo-Json -Depth 5 -Compress); $p["ContentType"] = "application/json" }
    try {
        $r = Invoke-WebRequest @p
        return [pscustomobject]@{ Status = [int]$r.StatusCode; Json = ($r.Content | ConvertFrom-Json) }
    }
    catch {
        if ($null -eq $_.Exception.Response) { throw }
        return [pscustomobject]@{ Status = [int]$_.Exception.Response.StatusCode; Json = $null }
    }
}

function Test-Status([string] $Name, [int[]] $Expected, [string] $Method, [string] $Path, [string] $Token, $Body = $null) {
    $actual = (Invoke-Api $Method $Path $Token $Body).Status
    $ok = $Expected -contains $actual
    $results.Add([pscustomobject]@{ Result = $(if ($ok) { "PASS" } else { "FAIL" }); Check = $Name; Expected = ($Expected -join "/"); Actual = $actual })
}

function Get-Token([string] $Email) {
    $r = Invoke-Api POST "/auth/login" $null @{ email = $Email; password = $Password }
    if ($r.Status -ne 200) { throw "Login failed for $Email (HTTP $($r.Status)). Is -Password the test database's seed password?" }
    return $r.Json.token
}

function ConvertTo-Base64Url([byte[]] $Bytes) { [Convert]::ToBase64String($Bytes).TrimEnd("=").Replace("+", "-").Replace("/", "_") }
function ConvertFrom-Base64Url([string] $Text) {
    $s = $Text.Replace("-", "+").Replace("_", "/"); switch ($s.Length % 4) { 2 { $s += "==" } 3 { $s += "=" } }
    [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($s))
}

function Get-SigningKey {
    if ($env:Jwt__SigningKey) { return $env:Jwt__SigningKey }
    $envFile = Join-Path $PSScriptRoot "..\.env"
    if (Test-Path $envFile) {
        $line = Get-Content $envFile | Where-Object { $_ -match '^\s*Jwt__SigningKey\s*=' } | Select-Object -First 1
        if ($line) { return ($line -split "=", 2)[1].Trim().Trim('"').Trim("'") }
    }
    return $null
}

# ---- 0. Wrong password first (a later successful login resets the failed-login counter) ----
Test-Status "Login with a wrong password" @(401) POST "/auth/login" $null @{ email = $CustomerEmail; password = "wrong-password" }

$ent = Get-Token $EnterpriseEmail
$za = Get-Token $ZoneAdminEmail
$cust = Get-Token $CustomerEmail
$other = Get-Token $OtherCustomerEmail

# Look up ids with the enterprise account.
$zaZone = [int](ConvertFrom-Base64Url ($za.Split(".")[1]) | ConvertFrom-Json).zoneId
$otherZone = ((Invoke-Api GET "/zones?pageSize=100" $ent).Json.items | Where-Object { $_.id -ne $zaZone -and $_.totalMeters -gt 0 } | Select-Object -First 1).id
$otherZoneMeter = (Invoke-Api GET "/meters?zoneId=$otherZone&pageSize=1" $ent).Json.items[0].id
$otherZoneUser = (Invoke-Api GET "/users?zoneId=$otherZone&role=customer&pageSize=1" $ent).Json.items[0].id
$otherId = (Invoke-Api GET "/me" $other).Json.id
$otherBill = (Invoke-Api GET "/bills?customerId=$otherId&pageSize=1" $ent).Json.items[0].id
$otherMeter = (Invoke-Api GET "/meters?ownerId=$otherId&pageSize=1" $ent).Json.items[0].id
$deactivated = (Invoke-Api GET "/users?status=Deactivated&pageSize=1" $ent).Json.items[0].email
Write-Host "Zone admin's zone: $zaZone; other zone: $otherZone (meter $otherZoneMeter, customer $otherZoneUser)"
Write-Host "Other customer: $otherId (bill $otherBill, meter $otherMeter); deactivated user: $deactivated"

# ---- 1. JWT problems -> 401 ----
Test-Status "No token" @(401) GET "/me" $null
Test-Status "Malformed token" @(401) GET "/me" "not.a.jwt"
$parts = $cust.Split(".")
$claims = ConvertFrom-Base64Url $parts[1] | ConvertFrom-Json
$claims.role = "enterprise"
$tampered = $parts[0] + "." + (ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes(($claims | ConvertTo-Json -Compress)))) + "." + $parts[2]
Test-Status "Tampered token (role changed to enterprise)" @(401) GET "/audit-logs" $tampered
$none = (ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes('{"alg":"none","typ":"JWT"}'))) + "." + $parts[1] + "."
Test-Status "Unsigned token (alg=none)" @(401) GET "/me" $none

$key = Get-SigningKey
if ($key) {
    $now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
    $h = ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes('{"alg":"HS256","typ":"JWT"}'))
    $payload = @{ sub = "$($claims.sub)"; role = "customer"; zoneId = $claims.zoneId; iss = "mdms-api"; aud = "mdms-clients"; iat = $now - 7200; nbf = $now - 7200; exp = $now - 3600 }
    $p = ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes(($payload | ConvertTo-Json -Compress)))
    $hmac = New-Object System.Security.Cryptography.HMACSHA256 (, [Text.Encoding]::UTF8.GetBytes($key))
    $sig = ConvertTo-Base64Url ($hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes("$h.$p")))
    Test-Status "Expired token (correctly signed, expired 1 hour ago)" @(401) GET "/me" "$h.$p.$sig"
}
else {
    Write-Warning "No Jwt__SigningKey found: skipping the expired-token check."
}
Test-Status "Valid token still works" @(200) GET "/me" $cust

# ---- 2. Wrong role -> 403 ----
Test-Status "Customer reads audit logs" @(403) GET "/audit-logs" $cust
Test-Status "Zone admin reads audit logs" @(403) GET "/audit-logs" $za
Test-Status "Customer opens the enterprise dashboard" @(403) GET "/dashboards/enterprise" $cust
Test-Status "Zone admin creates a zone" @(403) POST "/zones" $za @{}
Test-Status "Customer creates a meter" @(403) POST "/meters" $cust @{}
Test-Status "Customer changes enterprise settings" @(403) PUT "/enterprise-settings" $cust @{}
# An upload body, so the role check is reached (a request that is not an upload gets 415 first).
$upload = "--mdms`r`nContent-Disposition: form-data; name=`"file`"; filename=`"c.csv`"`r`nContent-Type: text/csv`r`n`r`nname,email,phone`r`n--mdms--`r`n"
Test-Status "Enterprise uses the zone CSV import" @(403) POST "/imports/customers/preview" $ent $upload

# ---- 3. Zone admin changes ids in the URL to another zone -> 404 (or 403) ----
$meterBody = @{ ownerId = 1; address = "12 Test Road Mangalore"; tariffCategory = "Domestic"; installedOn = "2025-01-01"; latitude = 12.9; longitude = 74.8 }
$userBody = @{ name = "Test Name"; email = "sectest.other@example.com"; phone = "+91 9876543210" }
$settingsBody = @{ highConsumptionKwh = 30; lowConsumptionKwh = 2; abnormalReadingsPerDay = 4; inactiveMeterHours = 72; email = $true; sms = $false; inApp = $true }
Test-Status "Zone admin opens another zone's meter" @(403, 404) GET "/meters/$otherZoneMeter" $za
Test-Status "Zone admin edits another zone's meter" @(403, 404) PUT "/meters/$otherZoneMeter" $za $meterBody
Test-Status "Zone admin deactivates another zone's meter" @(403, 404) POST "/meters/status" $za @{ meterIds = @($otherZoneMeter); status = "Deactivated" }
Test-Status "Zone admin reads another zone's readings" @(403, 404) GET "/meters/$otherZoneMeter/readings?from=2026-11-01&to=2026-11-24" $za
Test-Status "Zone admin opens another zone's customer" @(403, 404) GET "/users/$otherZoneUser" $za
Test-Status "Zone admin edits another zone's customer" @(403, 404) PUT "/users/$otherZoneUser" $za $userBody
Test-Status "Zone admin deactivates another zone's customer" @(403, 404) POST "/users/status" $za @{ userIds = @($otherZoneUser); status = "Deactivated" }
Test-Status "Zone admin opens another zone" @(403, 404) GET "/zones/$otherZone" $za
Test-Status "Zone admin edits another zone" @(403, 404) PUT "/zones/$otherZone" $za @{ name = "X"; location = "Y" }
Test-Status "Zone admin reads another zone's settings" @(403, 404) GET "/zones/$otherZone/settings" $za
Test-Status "Zone admin changes another zone's settings" @(403, 404) PUT "/zones/$otherZone/settings" $za $settingsBody
Test-Status "Zone admin reads another zone's consumption" @(403, 404) GET "/zones/$otherZone/consumption?from=2026-11-01&to=2026-11-24" $za
Test-Status "Zone admin opens another zone's dashboard" @(403, 404) GET "/dashboards/zone/$otherZone" $za
$leak = (Invoke-Api GET "/meters?zoneId=$otherZone" $za).Json.totalCount
$results.Add([pscustomobject]@{ Result = $(if ($leak -eq 0) { "PASS" } else { "FAIL" }); Check = "Zone admin lists meters with ?zoneId=$otherZone"; Expected = "0 rows"; Actual = "$leak rows" })

# ---- 4. Customer opens another customer's data -> 404 ----
Test-Status "Customer opens another customer's bill" @(403, 404) GET "/bills/$otherBill" $cust
Test-Status "Customer opens another customer's meter" @(403, 404) GET "/meters/$otherMeter" $cust
Test-Status "Customer reads another customer's readings" @(403, 404) GET "/meters/$otherMeter/readings?from=2026-11-01&to=2026-11-24" $cust
Test-Status "Customer opens another customer's profile" @(403, 404) GET "/users/$otherId" $cust
Test-Status "Customer opens another customer's dashboard" @(403, 404) GET "/dashboards/customer/$otherId" $cust
$leak = (Invoke-Api GET "/bills?customerId=$otherId" $cust).Json.totalCount
$results.Add([pscustomobject]@{ Result = $(if ($leak -eq 0) { "PASS" } else { "FAIL" }); Check = "Customer lists bills with ?customerId=$otherId"; Expected = "0 rows"; Actual = "$leak rows" })

# ---- 5. Deactivated user cannot log in ----
Test-Status "Deactivated user logs in ($deactivated)" @(401, 403) POST "/auth/login" $null @{ email = $deactivated; password = $Password }

$results | Format-Table -AutoSize | Out-String -Width 200 | Write-Host
$failed = @($results | Where-Object Result -eq "FAIL").Count
Write-Host ("{0} checks, {1} failed" -f $results.Count, $failed) -ForegroundColor $(if ($failed) { "Red" } else { "Green" })
if ($failed) { exit 1 }
