$ErrorActionPreference='Stop'
Set-Location (Resolve-Path "$PSScriptRoot\..\..")
$source=Join-Path $env:ProgramFiles 'Karing'
if ((Get-Item "$source\karing.exe").VersionInfo.FileVersion -ne '1.2.28+3100') {throw 'Requires Karing 1.2.28+3100'}
$vs=& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
$cmake="$vs\Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe"
$engine=(Resolve-Path "$(Split-Path (Get-Command flutter.bat).Source)\cache\artifacts\engine").Path.Replace('\','/')
& $cmake -S windows/local_runner -B build/local_runner -G 'Visual Studio 18 2026' -A x64 "-DENGINE=$engine" "-DCMAKE_GENERATOR_INSTANCE=$vs"
if ($LASTEXITCODE) {throw 'Configure failed'}
& $cmake --build build/local_runner --config Release --parallel 4
if ($LASTEXITCODE) {throw 'Compile failed'}
$out=New-Item -ItemType Directory -Force 'UserGuard VPN'
Copy-Item "$source\*.dll","$source\karingService.exe","$source\crashpad_handler.exe","build\local_runner\Release\karing.exe","LICENSE.md" -Destination $out.FullName -Force
robocopy "$source\data" "$out\data" /E /NFL /NDL /NJH /NJS /R:1 /W:1
if ($LASTEXITCODE -ge 8) {throw 'Runtime copy failed'}
$assets="$out\data\flutter_assets"
Copy-Item windows/launcher/privacy.html "$out\data\privacy.html" -Force
Copy-Item assets/txts/user_agreement_en.txt,assets/txts/user_agreement_cn.txt "$assets\assets\txts" -Force
foreach ($name in 'tray.ico','grey_tray.ico') {Copy-Item assets/images/userguard.ico "$assets\assets\images\$name" -Force}
foreach ($name in 'tray.png','grey_tray.png','app_icon_128.png','app_icon_256.png') {Copy-Item assets/images/userguard.png "$assets\assets\images\$name" -Force}
$meta=Get-Content "$assets\version.json" -Raw | ConvertFrom-Json
$meta.app_name='UserGuard VPN'
# Preserve the version and build number checked by the compiled Flutter app.
[IO.File]::WriteAllText("$assets\version.json",($meta | ConvertTo-Json -Compress))
Get-Item "$out\karing.exe" | Select-Object FullName
