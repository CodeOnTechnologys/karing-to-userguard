$ErrorActionPreference='Stop'
Set-Location (Resolve-Path "$PSScriptRoot\..\..")
# Pin the official x64 ZIP and Flutter 3.50.4 Windows development artifacts.
function Expand-VerifiedArchive($file, $url, $digest, $destination) {
    if (!(Test-Path $file)) {
        & curl.exe -fsSL --retry 3 $url -o "$file.part"
        if ($LASTEXITCODE) { throw "Download failed: $url" }
        Move-Item "$file.part" $file
    }
    if ((Get-FileHash $file).Hash -ne $digest) { throw "SHA256 mismatch: $file" }
    New-Item -ItemType Directory -Force $destination | Out-Null
    & tar.exe -xf $file -C $destination
    if ($LASTEXITCODE) { throw "Extraction failed: $file" }
}
New-Item -ItemType Directory -Force build | Out-Null
$temp = (New-Item -ItemType Directory "build\stage-$([guid]::NewGuid())").FullName
$source = "$temp\upstream"
$engine = "$temp/engine".Replace('\','/')
$base = 'https://storage.googleapis.com/flutter_infra_release/flutter/9cd60c2018612c4602571f959abc20236181c996'
try {
    Expand-VerifiedArchive build/3211.zip 'https://github.com/KaringX/karing/releases/download/v1.2.29.3211/karing_1.2.29.3211_windows_x64.zip' '804c8c27e9abdd5d8394a4cf91204e5d09a6fbaaf3611f79155c34855b43abf8' $source
    Expand-VerifiedArchive build/wrapper.zip "$base/windows-x64/flutter-cpp-client-wrapper.zip" 'B11D0C72A365921DBFDD2CF1B01540B67852E9EAF2199609746B22923C4A03B7' "$engine/windows-x64"
    Expand-VerifiedArchive build/flutter-release.zip "$base/windows-x64-release/windows-x64-flutter.zip" 'E2FC1D421180D52DBE50A3E95A5F5F1D8304D95964B98B2190A80DBE70114902' "$engine/windows-x64-release"
    if ((Get-Item "$source\karing.exe").VersionInfo.FileVersion -ne '1.2.29+3211' -or
        (Get-FileHash "$source\flutter_windows.dll").Hash -ne (Get-FileHash "$engine/windows-x64-release/flutter_windows.dll").Hash) {
        throw 'Unexpected Karing or Flutter engine build'
    }
    $vs=& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    $cmake="$vs\Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe"
    & $cmake -S windows/local_runner -B build/local_runner -G 'Visual Studio 18 2026' -A x64 "-DENGINE=$engine" "-DCMAKE_GENERATOR_INSTANCE=$vs"
    if ($LASTEXITCODE) {throw 'Configure failed'}
    & $cmake --build build/local_runner --config Release --parallel 4
    if ($LASTEXITCODE) {throw 'Compile failed'}
    $out=New-Item -ItemType Directory "$temp\UserGuard VPN"
    Copy-Item "$engine/windows-x64*/LICENSE.*.md","$source\*.dll","$source\karingService.exe","$source\crashpad_handler.exe","build\local_runner\Release\karing.exe","LICENSE.md" -Destination $out.FullName -Force
    robocopy "$source\data" "$out\data" /E /NFL /NDL /NJH /NJS /R:1 /W:1
    if ($LASTEXITCODE -ge 8) {throw 'Runtime copy failed'}
    $assets="$out\data\flutter_assets"
    Copy-Item windows/launcher/privacy.html "$out\data\privacy.html" -Force
    Copy-Item assets/txts/user_agreement_en.txt,assets/txts/user_agreement_cn.txt "$assets\assets\txts" -Force
    foreach ($name in 'tray.ico','grey_tray.ico') {Copy-Item assets/images/userguard.ico "$assets\assets\images\$name" -Force}
    foreach ($name in 'tray.png','grey_tray.png','app_icon_128.png','app_icon_256.png') {Copy-Item assets/images/userguard.png "$assets\assets\images\$name" -Force}
    $meta=Get-Content "$assets\version.json" -Raw | ConvertFrom-Json
    $meta.app_name='UserGuard VPN'
    # The verified 3211 ZIP still carries 3210 in the asset manifest.
    $meta.build_number='3211'
    [IO.File]::WriteAllText("$assets\version.json",($meta | ConvertTo-Json -Compress))
    $package = (New-Item -ItemType Directory -Force build/package).FullName
    $target = "$package\UserGuard VPN"
    if (Test-Path $target) { Move-Item -LiteralPath $target -Destination "$temp\previous" }
    try { Move-Item -LiteralPath $out.FullName -Destination $target }
    catch {
        if (Test-Path "$temp\previous") { Move-Item "$temp\previous" $target }
        throw
    }
    Get-ChildItem -LiteralPath $target -File -Recurse -Force | ForEach-Object {
        [pscustomobject]@{path=$_.FullName.Substring($target.Length+1); hash=(Get-FileHash -LiteralPath $_.FullName).Hash}
    } | ConvertTo-Json | Set-Content build/runtime-sha256.json -Encoding UTF8
    Get-Item "$target\karing.exe" | Select-Object FullName
} finally {
    if ((Split-Path $temp) -eq (Resolve-Path build).Path -and (Split-Path $temp -Leaf) -like 'stage-*') {
        Remove-Item -LiteralPath $temp -Force -Recurse
    }
}
