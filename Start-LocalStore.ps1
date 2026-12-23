# Local Windows store. Run from PowerShell with: .\Start-LocalStore.ps1
[CmdletBinding()]
param([string]$Server = '.\SQLEXPRESS03')
$ErrorActionPreference = 'Stop'
$apiPort = 5207
$webPort = 3027
$hostIp = '127.0.0.6'
$webUrl = "http://$hostIp" + ':' + $webPort
$apiDir = Join-Path $PSScriptRoot 'backend\src\StoreManagement.API'
$webDir = Join-Path $PSScriptRoot 'web'
$binary = Join-Path $apiDir 'bin\WebStore\net10.0\StoreManagement.API.dll'
$setupFile = Join-Path (Split-Path $binary) 'first-run.txt'
if ($Server -notmatch '^[a-zA-Z0-9_.()\\-]+$') { throw 'Specify a local SQL Server instance name.' }
if (Get-NetTCPConnection -State Listen -LocalPort $apiPort,$webPort -ErrorAction SilentlyContinue) {
    throw "Port $apiPort or $webPort is in use. Check whether the store is already running at $webUrl."
}
$old = @{}
foreach ($key in 'STORE_WEB_SQL','DEMO_API_PORT','DEMO_PREVIEW','NEXT_PUBLIC_STORE_MODE','NEXT_TELEMETRY_DISABLED','PORT') {
    $old[$key] = [Environment]::GetEnvironmentVariable($key)
}
$api = $null
$ui = $null
Push-Location $webDir
try {
    $env:DEMO_API_PORT = "$apiPort"
    $env:PORT = "$webPort"
    $env:DEMO_PREVIEW = '1'
    $env:NEXT_PUBLIC_STORE_MODE = 'sql'
    $env:NEXT_TELEMETRY_DISABLED = '1'
    $env:STORE_WEB_SQL = $null

    dotnet build $apiDir -c WebStore -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'API build failed.' }
    if (!(Test-Path -LiteralPath 'node_modules\next\dist\bin\next')) {
        npm.cmd ci
        if ($LASTEXITCODE -ne 0) { throw 'Dependency installation failed.' }
    }
    npm.cmd run build
    if ($LASTEXITCODE -ne 0) { throw 'Web build failed.' }

    sqlcmd -S $Server -d master -E -C -b -Q "IF DB_ID(N'SystemStoreWeb') IS NULL EXEC(N'CREATE DATABASE [SystemStoreWeb]');"
    if ($LASTEXITCODE -ne 0) { throw 'Could not initialize SystemStoreWeb.' }
    $env:STORE_WEB_SQL = "Server=$Server;Database=SystemStoreWeb;Integrated Security=true;TrustServerCertificate=true"
    $api = Start-Process -FilePath dotnet -ArgumentList ('"' + $binary + '"') -WindowStyle Hidden -PassThru
    $env:STORE_WEB_SQL = $null
    $ui = Start-Process -FilePath node -ArgumentList 'node_modules/next/dist/bin/next','start','-H',$hostIp,'-p',"$webPort" -WindowStyle Hidden -PassThru
    for ($i=0; $i -lt 60; $i++) {
        Start-Sleep -Milliseconds 500
        if ($api.HasExited -or $ui.HasExited) { throw 'A server stopped during startup. Check SQL Server and local ports.' }
        $status = curl.exe --noproxy '*' --max-time 2 -s -o NUL -w '%{http_code}' -X POST -H 'X-Store-Demo: 1' "$webUrl/api/v1/store/start"
        if ($status -eq '401') { break }
    }
    if ($status -ne '401') { throw 'The store login endpoint did not become ready.' }
    Write-Host "Store ready at $webUrl (API PID $($api.Id), Web PID $($ui.Id))"
    if (Test-Path -LiteralPath $setupFile) { Write-Host "First-time activation code file: $setupFile" }
} catch {
    foreach ($child in $ui,$api) {
        if ($null -ne $child -and !$child.HasExited) { Stop-Process -InputObject $child }
    }
    throw
} finally {
    Pop-Location
    foreach ($key in $old.Keys) { [Environment]::SetEnvironmentVariable($key, $old[$key]) }
}
