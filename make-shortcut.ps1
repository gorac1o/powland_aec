$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $root "InvertorMonitor.exe"
if (-not (Test-Path $exe)) {
    throw "InvertorMonitor.exe not found"
}
$desktop = [Environment]::GetFolderPath("Desktop")
$lnkPath = Join-Path $desktop "Инвертор.lnk"
$shell = New-Object -ComObject WScript.Shell
$lnk = $shell.CreateShortcut($lnkPath)
$lnk.TargetPath = $exe
$lnk.WorkingDirectory = $root
$lnk.WindowStyle = 1
$lnk.Description = "Виджет инвертора"
$lnk.IconLocation = "$exe,0"
$lnk.Save()
Write-Host "Shortcut: $lnkPath"
