param([Parameter(Mandatory)][string]$Zip)
$ErrorActionPreference='Stop'
$id=[guid]::NewGuid().ToString('N')
$name="SystemStoreSetupTest_$id"
$root=Join-Path (Split-Path $PSScriptRoot) "desktop\StoreManagement.Desktop\obj\setup-$id"
$source=Join-Path $root 'extracted'
Expand-Archive -LiteralPath $Zip -DestinationPath $source
$setup=Join-Path $source 'Install-SystemStore.ps1'
try {
    foreach ($mode in 'New','Connect','Upgrade') {
        & $setup -Mode $mode -Database $name -Root $root -NoShortcut
        $count=sqlcmd -S '.\SQLEXPRESS03' -E -C -b -d $name -h -1 -W -Q 'SET NOCOUNT ON; SELECT COUNT(*) FROM dbo.__EFMigrationsHistory'
        if ($LASTEXITCODE -ne 0 -or [int]$count -lt 1) { throw 'Migrations missing.' }
    }
} finally {
    sqlcmd -S '.\SQLEXPRESS03' -E -C -d master -b -Q "IF DB_ID('$name') IS NOT NULL DROP DATABASE [$name]"
    if ($LASTEXITCODE -ne 0) { throw "Test database cleanup failed: $name" }
}
