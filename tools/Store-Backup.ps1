# Windows PowerShell 5.1. All file paths are local to the SQL Server service.
[CmdletBinding()]
param(
    [ValidateSet('Backup','RestoreCopy','Schedule')][string]$Action='Backup',
    [ValidatePattern('^[a-zA-Z0-9_.-]+(\\[a-zA-Z0-9_]+)?$')][string]$Server='.\SQLEXPRESS03',
    [ValidatePattern('^[A-Za-z][A-Za-z0-9_]{0,79}$')][string]$Database='StoreManagement',
    [string]$Folder,
    [string]$File,
    [ValidatePattern('^([01]\d|2[0-3]):[0-5]\d$')][string]$At='22:00'
)
$ErrorActionPreference = 'Stop'
if ($Database -in @('master','model','msdb','tempdb')) { throw 'Select an application database.' }
if ($Action -eq 'Schedule') {
    if ($File) { throw 'Scheduled backups always use a new filename.' }
    if ($Folder -and ($Folder -notmatch '^[A-Za-z]:\\' -or $Folder -match '["\r\n]')) { throw 'Use an absolute Windows folder.' }
    $name = 'SystemStore-Backup-' + ($Server -replace '\\','-') + '-' + $Database
    $arguments = '-NoProfile -NonInteractive -File "' + $PSCommandPath + '" -Server "' + $Server + '" -Database "' + $Database + '"'
    if ($Folder) { $arguments += ' -Folder "' + $Folder.TrimEnd('\') + '"' }
    $task = New-ScheduledTaskAction -Execute "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -Argument $arguments
    $trigger = New-ScheduledTaskTrigger -Daily -At ([datetime]::ParseExact($At,'HH:mm',[cultureinfo]::InvariantCulture))
    $settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew
    Register-ScheduledTask -TaskName $name -Action $task -Trigger $trigger -Settings $settings -Description "Verify daily SQL backups for $Database. Runs as the signed-in user."
    return
}
$connection = New-Object System.Data.SqlClient.SqlConnection "Server=$Server;Database=master;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=SystemStoreBackup"
function Invoke-StoreQuery([string]$Sql, [hashtable]$Values=@{}) {
    $cmd=$connection.CreateCommand()
    try {
        $cmd.CommandTimeout=1800
        $cmd.CommandText=$Sql
        foreach ($key in $Values.Keys) { $null=$cmd.Parameters.AddWithValue("@$key",$Values[$key]) }
        $table=New-Object System.Data.DataTable
        $reader=$cmd.ExecuteReader()
        try { if ($reader.FieldCount -gt 0) { $table.Load($reader) } }
        finally { $reader.Dispose() }
        $table.Rows
    } finally { $cmd.Dispose() }
}
try {
    $connection.Open()
    $paths=Invoke-StoreQuery "SELECT SERVERPROPERTY('InstanceDefaultBackupPath') AS BackupDir, SERVERPROPERTY('InstanceDefaultDataPath') AS DataDir, SERVERPROPERTY('InstanceDefaultLogPath') AS LogDir"
    if ($Action -eq 'Backup') {
        if ($File) { throw 'Backup filenames are generated automatically.' }
        if (!$Folder) { $Folder=[string]$paths.BackupDir }
        if ($Folder -notmatch '^[A-Za-z]:\\') { throw 'Specify a folder writable by SQL Server.' }
        $File=$Folder.TrimEnd('\') + '\' + $Database + '_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '_' + [guid]::NewGuid().ToString('N') + '.bak'
        Invoke-StoreQuery "BACKUP DATABASE [$Database] TO DISK=@path WITH COPY_ONLY, CHECKSUM, STOP_ON_ERROR" @{path=$File}
    } elseif (!$File -or $File -notmatch '^[A-Za-z]:\\.+\.bak$') { throw 'Specify the absolute .bak file path.' }
    $headers=@(Invoke-StoreQuery 'RESTORE HEADERONLY FROM DISK=@path' @{path=$File})
    if ($headers.Count -ne 1 -or $headers[0].DatabaseName -ne $Database -or $headers[0].BackupType -ne 1 -or !$headers[0].HasBackupChecksums) {
        throw 'Expected a single full backup with checksums for the selected database.'
    }
    Invoke-StoreQuery 'RESTORE VERIFYONLY FROM DISK=@path WITH CHECKSUM' @{path=$File}
    $copy=$null
    if ($Action -eq 'RestoreCopy') {
        $files=@(Invoke-StoreQuery 'RESTORE FILELISTONLY FROM DISK=@path' @{path=$File})
        $copy='SystemStoreRestore_' + [guid]::NewGuid().ToString('N')
        $moves=foreach ($entry in $files) {
            if ($entry.Type -eq 'D') { $dir=[string]$paths.DataDir; $ext='.mdf' }
            elseif ($entry.Type -eq 'L') { $dir=[string]$paths.LogDir; $ext='.ldf' }
            else { throw 'Unsupported database file type.' }
            if (!$dir) { throw 'SQL Server default directory missing.' }
            $target=$dir.TrimEnd('\')+'\'+$copy+'_'+[int]$entry.FileId+$ext
            "MOVE N'" + $entry.LogicalName.Replace("'","''") + "' TO N'" + $target.Replace("'","''") + "'"
        }
        $sql="IF DB_ID(N'$copy') IS NOT NULL THROW 50000, 'Copy already exists', 1; RESTORE DATABASE [$copy] FROM DISK=@path WITH CHECKSUM, RECOVERY, " + ($moves -join ', ')
        Invoke-StoreQuery $sql @{path=$File}
        Invoke-StoreQuery "DBCC CHECKDB ([$copy]) WITH NO_INFOMSGS, ALL_ERRORMSGS"
    }
    [pscustomobject]@{ Database=$Database; File=$File; Finished=$headers[0].BackupFinishDate; Verified=$true; RestoredDatabase=$copy }
} finally { $connection.Dispose() }
