; 휴압축 설치 마법사 (Inno Setup 6) — ISCC setup.iss
#define Ver "1.2"

[Setup]
AppId={{B7D3A2E4-5C1F-4A86-9E0D-48755A21C0F3}
AppName=휴압축
AppVersion={#Ver}
AppVerName=휴압축 {#Ver}
AppPublisher=휴롬
VersionInfoVersion={#Ver}.0.0
VersionInfoCompany=휴롬
VersionInfoDescription=휴압축 설치
DefaultDirName={localappdata}\Programs\HuZip
DefaultGroupName=휴압축
PrivilegesRequired=lowest
OutputDir=out
OutputBaseFilename=HuZip_Setup
SetupIconFile=..\icon\huzip.ico
UninstallDisplayIcon={app}\HuZip.exe
UninstallDisplayName=휴압축
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=force
DisableProgramGroupPage=yes

[Languages]
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"

[Tasks]
Name: "desktopicon"; Description: "바탕화면에 바로가기 만들기"
Name: "assoc"; Description: "압축 파일(zip · 7z · rar 등)을 휴압축으로 열기 — 설치 끝에 「기본 앱 선택」 창이 뜹니다"
Name: "menu"; Description: "탐색기 오른쪽 클릭 메뉴에 휴압축 넣기"

[Files]
Source: "..\HuZip.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\engine\*"; DestDir: "{app}\engine"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\휴압축"; Filename: "{app}\HuZip.exe"
Name: "{autodesktop}\휴압축"; Filename: "{app}\HuZip.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\HuZip.exe"; Parameters: "/register"; Tasks: assoc; Flags: nowait runhidden skipifsilent; StatusMsg: "기본 프로그램 등록 중..."
Filename: "{app}\HuZip.exe"; Parameters: "/register /quiet"; Tasks: assoc; Flags: nowait runhidden; Check: WizardSilent
Filename: "{app}\HuZip.exe"; Description: "휴압축 바로 실행"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\HuZip.exe"; Parameters: "/unregister"; Flags: runhidden; RunOnceId: "HuZipUnreg"
