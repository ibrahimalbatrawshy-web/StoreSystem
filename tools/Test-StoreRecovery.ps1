[CmdletBinding()]
param([ValidatePattern('^[a-zA-Z0-9_.-]+(\\[a-zA-Z0-9_]+)?$')][string]$Server='.\SQLEXPRESS03')
$ErrorActionPreference='Stop'
$name='SystemStoreRecoveryTest_'+[guid]::NewGuid().ToString('N')
$script=Join-Path $PSScriptRoot 'Store-Backup.ps1'
function Invoke-RecoverySql([string]$Query) {
    $lines=sqlcmd -S $Server -E -C -d master -b -h -1 -W -Q "SET NOCOUNT ON; $Query"
    if ($LASTEXITCODE -ne 0) { throw ($lines -join ' ') }
    ($lines -join '').Trim()
}
$copy=$null
Invoke-RecoverySql "CREATE DATABASE [$name]"
try {
    Invoke-RecoverySql "CREATE TABLE [$name].dbo.DayEnd(Receipt int, Cash decimal(12,2), Stock int, Debt int); INSERT [$name].dbo.DayEnd VALUES (1,57,9,40)"
    $backup=& $script -Server $Server -Database $name
    Invoke-RecoverySql "INSERT [$name].dbo.DayEnd VALUES (2,59,8,40)"
    $restore=& $script -Action RestoreCopy -File $backup.File -Server $Server -Database $name
    $copy=$restore.RestoredDatabase
    if ($copy -notmatch '^SystemStoreRestore_[a-f0-9]{32}$') { throw 'Invalid restore output.' }
    $result=Invoke-RecoverySql "SELECT COUNT(*) FROM [$copy].dbo.DayEnd WHERE Receipt=1 AND Cash=57 AND Stock=9 AND Debt=40; SELECT COUNT(*) FROM [$copy].dbo.DayEnd; SELECT COUNT(*) FROM [$name].dbo.DayEnd"
    if ($result -ne '112') {throw "Unexpected restore result $result"}
    $restore
} finally {
    if ($copy -match '^SystemStoreRestore_[a-f0-9]{32}$') { Invoke-RecoverySql "DROP DATABASE [$copy]" }
    Invoke-RecoverySql "DROP DATABASE [$name]"
}
