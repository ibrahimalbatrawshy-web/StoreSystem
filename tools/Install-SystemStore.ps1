# Windows PowerShell. The default mode connects to a prepared database without changing its schema.
[CmdletBinding()]
param(
    [ValidateSet('Connect','New','Upgrade')][string]$Mode='Connect',
    [ValidatePattern('^[a-zA-Z0-9_.-]+(\\[a-zA-Z0-9_]+)?$')][string]$Server='.\SQLEXPRESS03',
    [ValidatePattern('^[A-Za-z][A-Za-z0-9_]{0,79}$')][string]$Database='StoreManagement',
    [string]$Root=(Join-Path $env:LOCALAPPDATA 'SystemStore'),
    [switch]$SharedShortcut,
    [switch]$NoShortcut
)
$ErrorActionPreference='Stop'
if ($Database -in @('master','model','msdb','tempdb','SystemStoreWeb')) { throw 'Choose a dedicated desktop database.' }
$runtime=dotnet --list-runtimes
foreach ($dependency in 'Microsoft.WindowsDesktop.App','Microsoft.AspNetCore.App') {
    if (!($runtime -match "^$dependency 10\.")) { throw "Install $dependency 10 for Windows before setup." }
}
$payload=Join-Path $PSScriptRoot 'app'
if (!(Test-Path (Join-Path $payload 'StoreManagement.Desktop.exe'))) { throw 'Extract the entire distribution before installing.' }
$cs="Server=$Server;Database=$Database;Integrated Security=True;TrustServerCertificate=True"
$master=New-Object System.Data.SqlClient.SqlConnection "Server=$Server;Database=master;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
try {
    $master.Open()
    $cmd=$master.CreateCommand()
    $cmd.CommandText="SELECT CASE WHEN DB_ID(N'$Database') IS NULL THEN 0 ELSE 1 END"
    $exists=$cmd.ExecuteScalar()
    if ($Mode -eq 'New' -and $exists) { throw 'New mode refuses to modify an existing database.' }
    if ($Mode -ne 'New' -and !$exists) { throw 'Database not found. For first setup use -Mode New with an unused name.' }
    if ($Mode -eq 'Upgrade') {
        $cmd.CommandText="SELECT OBJECT_ID(N'[$Database].dbo.__EFMigrationsHistory'), OBJECT_ID(N'[$Database].Sales.SalesInvoices')"
        $reader=$cmd.ExecuteReader()
        if (!$reader.Read() -or $reader.IsDBNull(0) -or $reader.IsDBNull(1)) { throw 'Expected an existing desktop store.' }
        $reader.Close()
        $backup=& (Join-Path $PSScriptRoot 'Store-Backup.ps1') -Database $Database -Server $Server
        if (!$backup.Verified) { throw 'Upgrade requires a verified backup.' }
        Write-Host "Pre-upgrade backup: $($backup.File)"
    }
} finally { $master.Dispose() }
$release=Join-Path $Root ('versions\'+[guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory -Path $release -Force
Get-ChildItem -LiteralPath $payload | Copy-Item -Destination $release -Recurse
Set-Content -LiteralPath (Join-Path $release 'store.connection') -Value $cs -Encoding UTF8
$exe=Join-Path $release 'StoreManagement.Desktop.exe'
$option=if ($Mode -eq 'Connect') { '--check-store' } else { '--prepare-store' }
$process=Start-Process -FilePath $exe -WorkingDirectory $release -ArgumentList $option -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Setup failed. See $release\logs. Existing shortcuts were not changed." }
if (!$NoShortcut) {
    $shell=New-Object -ComObject WScript.Shell
    $names = @('SystemStore','SystemStore Devices')
    if ($SharedShortcut) { $names += 'SystemStore Shared' }
    foreach ($name in $names) {
        $link=$shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) "$name.lnk"))
        $link.TargetPath=$exe
        $link.WorkingDirectory=$release
        $link.Arguments=switch ($name) { 'SystemStore Shared' { '--shared' } 'SystemStore Devices' { '--devices' } default { '' } }
        $link.Save()
    }
}
Write-Host "Ready: $exe"
Write-Host "Connected to $Server / $Database"
