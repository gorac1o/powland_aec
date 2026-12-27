@echo off
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0make-icon.ps1"
if errorlevel 1 (
  echo Icon build failed.
  exit /b 1
)
"%CSC%" /nologo /target:winexe /optimize+ /win32icon:"%~dp0logo.ico" /out:"%~dp0InvertorMonitor.exe" ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /r:System.Web.Extensions.dll /r:System.Security.dll ^
  /r:System.Runtime.dll ^
  /r:System.Runtime.WindowsRuntime.dll ^
  /r:System.Runtime.InteropServices.WindowsRuntime.dll ^
  /r:"%WINDIR%\System32\WinMetadata\Windows.Foundation.winmd" ^
  /r:"%WINDIR%\System32\WinMetadata\Windows.Data.winmd" ^
  /r:"%WINDIR%\System32\WinMetadata\Windows.UI.winmd" ^
  "%~dp0src\Program.cs" "%~dp0src\MainForm.cs" "%~dp0src\CloudClient.cs" ^
  "%~dp0src\Snapshot.cs" "%~dp0src\SettingsStore.cs" "%~dp0src\JsonUtil.cs" ^
  "%~dp0src\DebugLog.cs" "%~dp0src\ToastNotifier.cs" ^
  "%~dp0src\LightHistory.cs" "%~dp0src\CalendarPopup.cs" "%~dp0src\LightStore.cs" ^
  "%~dp0src\Lang.cs"
if errorlevel 1 (
  echo Build failed.
  exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0make-shortcut.ps1"
if errorlevel 1 (
  echo Shortcut creation failed.
  exit /b 1
)
echo Built InvertorMonitor.exe
