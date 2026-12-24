#define Root "..\..\..\"
#define Product "UserGuard VPN"
#define Launcher "UserGuard VPN.exe"
#define Package Root + "build\package\"
#define Runtime "UserGuard VPN\"
[Setup]
AppName={#Product}
AppVersion=0.0.02
AppPublisher=UserGuard
VersionInfoDescription=UserGuard VPN Setup
VersionInfoProductName={#Product}
VersionInfoVersion=0.0.2.0
VersionInfoTextVersion=0.0.02
VersionInfoProductTextVersion=0.0.02
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#ifdef TestInstall
AppId=UserGuardVPN.PackagingTest
PrivilegesRequired=lowest
DefaultDirName={localappdata}\UserGuardPackagingTest
OutputBaseFilename=TestSetup
#else
AppId={{B6900AE9-3975-4BFA-82DE-D2D728ECC2A6}
PrivilegesRequired=admin
DefaultDirName={autopf}\UserGuard VPN
OutputBaseFilename=UserGuard-VPN-Setup
#endif
OutputDir={#Root}build\installer
UninstallDisplayIcon={app}\{#Launcher}
SetupIconFile={#Root}windows\runner\resources\app_icon.ico
WizardStyle=modern
WizardImageFile={#Root}build\installer\panel.bmp
WizardSmallImageFile={#Root}build\installer\mark.bmp
DisableWelcomePage=no
DisableProgramGroupPage=yes
DisableDirPage=yes
DisableReadyPage=no
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=no
RestartApplications=no

[Messages]
WelcomeLabel1=Install UserGuard VPN
WelcomeLabel2=Setup will install UserGuard VPN on your PC.%n%nYour existing profiles and settings will stay in place. If you are upgrading, exit UserGuard VPN from the system tray before continuing.
FinishedLabel=UserGuard VPN is ready. Open it from the Start menu and approve the Windows administrator prompt for TUN mode.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "COPYING.txt"; DestDir: "{app}\UserGuard VPN"; Flags: ignoreversion
Source: "{#Package}{#Runtime}LICENSE.*.md"; DestDir: "{app}\UserGuard VPN"; Flags: ignoreversion
Source: "{#Package}{#Launcher}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Package}{#Runtime}*.dll"; DestDir: "{app}\UserGuard VPN"; Flags: ignoreversion
Source: "{#Package}{#Runtime}karing.exe"; DestDir: "{app}\UserGuard VPN"; Flags: ignoreversion
Source: "{#Package}{#Runtime}karingService.exe"; DestDir: "{app}\UserGuard VPN"; Flags: ignoreversion
Source: "{#Package}{#Runtime}crashpad_handler.exe"; DestDir: "{app}\UserGuard VPN"; Flags: ignoreversion
Source: "{#Package}{#Runtime}LICENSE.md"; DestDir: "{app}\UserGuard VPN"; Flags: ignoreversion
Source: "{#Package}{#Runtime}data\*"; DestDir: "{app}\UserGuard VPN\data"; Excludes: "*.log,*.dmp,*.bak"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
#ifdef TestInstall
Name: "{app}\TestMenu\{#Product}"; Filename: "{app}\{#Launcher}"; WorkingDir: "{app}"
Name: "{app}\TestDesktop\{#Product}"; Filename: "{app}\{#Launcher}"; WorkingDir: "{app}"; Tasks: desktopicon
#else
Name: "{autoprograms}\{#Product}"; Filename: "{app}\{#Launcher}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#Product}"; Filename: "{app}\{#Launcher}"; WorkingDir: "{app}"; Tasks: desktopicon
#endif
