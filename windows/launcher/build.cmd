@echo off
cd /d "%~dp0..\.."
if not exist build\package mkdir build\package
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /win32manifest:windows\launcher\launcher.manifest /platform:x64 /win32icon:windows\runner\resources\app_icon.ico /out:"build\package\UserGuard VPN.exe" /reference:System.Drawing.dll /resource:windows\launcher\AboutLabels.txt,AboutLabels /resource:windows\launcher\Flags.png,Flags.png windows\launcher\ServerFlags.cs windows\launcher\SubscriptionInfo.cs windows\launcher\TrayLabel.cs windows\launcher\Dashboard.cs windows\launcher\AboutName.cs /reference:Accessibility.dll /reference:System.Web.Extensions.dll /resource:windows\launcher\ProfileTitles.txt,ProfileTitles windows\launcher\Launcher.cs windows\launcher\NewSubscription.cs
