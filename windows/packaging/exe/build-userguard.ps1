param([switch]$TestInstall)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$runtime = Join-Path $root 'UserGuard VPN'
$meta = Get-Content "$runtime\data\flutter_assets\version.json" -Raw | ConvertFrom-Json
if ((Get-Item "$runtime\karing.exe").VersionInfo.FileVersion -ne '1.2.28+3100' -or
    "$($meta.version)+$($meta.build_number)" -ne '1.2.28+3100') {
    throw 'The Windows runner and Flutter assets must both match Karing 1.2.28+3100.'
}
$out = Join-Path $root 'build\installer'
New-Item -ItemType Directory -Path $out -Force | Out-Null
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe","${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe","$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$iscc) { $iscc = (Get-Command ISCC.exe).Source }
Add-Type -AssemblyName System.Drawing
$logo = [Drawing.Image]::FromFile("$root\UserGuard VPN\data\flutter_assets\assets\images\app_icon_128.png")
try {
    foreach ($panel in @($true,$false)) {
        if ($panel) { $w=492; $h=942; $size=288; $y=245; $file='panel.bmp' }
        else { $w=165; $h=165; $size=155; $y=5; $file='mark.bmp' }
        $bmp = [Drawing.Bitmap]::new($w,$h,[Drawing.Imaging.PixelFormat]::Format24bppRgb)
        $g = [Drawing.Graphics]::FromImage($bmp)
        try {
            $g.Clear([Drawing.Color]::White)
            $g.InterpolationMode = 'HighQualityBicubic'
            $g.DrawImage($logo,[int](($w-$size)/2),$y,$size,$size)
            if ($panel) {
                $font = [Drawing.Font]::new('Segoe UI',46,[Drawing.FontStyle]::Bold,[Drawing.GraphicsUnit]::Pixel)
                $title = 'UserGuard VPN'
                $g.DrawString($title,$font,[Drawing.Brushes]::MidnightBlue,[single](($w-$g.MeasureString($title,$font).Width)/2),[single]565)
                $font.Dispose()
                $g.FillRectangle([Drawing.Brushes]::DodgerBlue,187,660,118,7)
            }
            $bmp.Save("$out\$file",[Drawing.Imaging.ImageFormat]::Bmp)
        } finally { $g.Dispose(); $bmp.Dispose() }
    }
} finally { $logo.Dispose() }
$options = @('/Qp')
if ($TestInstall) { $options += '/DTestInstall' }
& $iscc @options "$PSScriptRoot\userguard.iss"
if ($LASTEXITCODE) { throw "Inno Setup failed ($LASTEXITCODE)" }
