param(
    [Parameter(Mandatory = $true)]
    [string] $BaseUrl
)

$BaseUrl = $BaseUrl.TrimEnd('/')
$checks = @(
    @{ Path = '/health'; Expect = 200 },
    @{ Path = '/api/v1/availability'; Expect = 200 },
    @{ Path = '/ketersediaan'; Expect = 200 },
    @{ Path = '/status'; Expect = 200 }
)

$failures = 0
foreach ($check in $checks) {
    $url = $BaseUrl + $check.Path
    try {
        $response = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 30
        $status = [int] $response.StatusCode
    }
    catch {
        if ($_.Exception.Response) {
            $status = [int] $_.Exception.Response.StatusCode
        }
        else {
            $status = -1
        }
    }

    '{0} -> {1}' -f $check.Path, $status
    if ($status -ne $check.Expect) {
        $failures++
    }
}

if ($failures -gt 0) {
    throw "Smoke test failed: $failures check(s) did not return the expected status."
}

'Smoke test OK'
