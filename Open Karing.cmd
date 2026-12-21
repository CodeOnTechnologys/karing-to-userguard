@echo off
setlocal
set "app=%ProgramFiles%\Karing\karing.exe"
if not exist "%app%" (
  echo Karing was not found in Program Files.
  pause
  exit /b 1
)
powershell.exe -NoProfile -Command "$p = Get-Process -Name karing -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1; if (!$p) {exit 1}; Add-Type -Namespace Desktop -Name Window -MemberDefinition ('[System.Runtime.InteropServices.DllImport(' + [char]34 + 'user32.dll' + [char]34 + ')] public static extern bool ShowWindowAsync(System.IntPtr h, int cmd);'); [void][Desktop.Window]::ShowWindowAsync($p.MainWindowHandle,9); [void](New-Object -ComObject WScript.Shell).AppActivate($p.Id); exit 0"
if errorlevel 1 start "" /D "%ProgramFiles%\Karing" "%app%"
