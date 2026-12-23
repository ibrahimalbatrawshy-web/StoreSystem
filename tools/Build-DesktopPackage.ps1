$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot
$dir=Join-Path $repo ('output\SystemStore-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
$null=New-Item -ItemType Directory -Path $dir
dotnet publish (Join-Path $repo 'desktop\StoreManagement.Desktop') -c Release --no-restore -o (Join-Path $dir 'app')
if ($LASTEXITCODE -ne 0) { throw 'Publish failed. Restore SystemStore.slnx first.' }
foreach ($file in 'Install-SystemStore.ps1','Store-Backup.ps1') {
    Copy-Item (Join-Path $PSScriptRoot $file) $dir
}
Copy-Item (Join-Path $repo 'docs\DELIVERY_AR.md') $dir
Compress-Archive -Path "$dir\*" -DestinationPath "$dir.zip"
Write-Host "$dir.zip"
