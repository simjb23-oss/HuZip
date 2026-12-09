; 휴압축 설치 마법사 (Inno Setup 6) — ISCC setup.iss   (한국어 · English · 中文)
#define Ver "1.2"

[Setup]
AppId={{B7D3A2E4-5C1F-4A86-9E0D-48755A21C0F3}
AppName={cm:AppTitle}
AppVersion={#Ver}
AppVerName={cm:AppTitle} {#Ver}
AppPublisher=Hurom
VersionInfoVersion={#Ver}.0.0
VersionInfoCompany=Hurom
VersionInfoDescription=HuZip Setup
DefaultDirName={localappdata}\Programs\HuZip
DefaultGroupName={cm:AppTitle}
PrivilegesRequired=lowest
OutputDir=out
OutputBaseFilename=HuZip_Setup
SetupIconFile=..\icon\huzip.ico
UninstallDisplayIcon={app}\HuZip.exe
UninstallDisplayName={cm:AppTitle}
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=force
DisableProgramGroupPage=yes
ShowLanguageDialog=auto

[Languages]
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "zh"; MessagesFile: "i18n\zh.isl"

[CustomMessages]
ko.AppTitle=휴압축
en.AppTitle=HuZip
zh.AppTitle=休压缩
ko.TaskDesktop=바탕화면에 바로가기 만들기
en.TaskDesktop=Create a desktop shortcut
zh.TaskDesktop=创建桌面快捷方式
ko.TaskAssoc=압축 파일(zip · 7z · rar 등)을 휴압축으로 열기 — 설치 끝에 「기본 앱 선택」 창이 뜹니다
en.TaskAssoc=Open archives (zip · 7z · rar etc.) with HuZip — the "Default apps" window opens when setup finishes
zh.TaskAssoc=用休压缩打开压缩文件（zip · 7z · rar 等）— 安装结束时会弹出“默认应用”设置窗口
ko.TaskMenu=탐색기 오른쪽 클릭 메뉴에 휴압축 넣기
en.TaskMenu=Add HuZip to the Explorer right-click menu
zh.TaskMenu=将休压缩添加到资源管理器右键菜单
ko.StatusReg=기본 프로그램 등록 중...
en.StatusReg=Registering the default program...
zh.StatusReg=正在注册默认程序...
ko.RunNow=휴압축 바로 실행
en.RunNow=Launch HuZip now
zh.RunNow=立即运行休压缩

[Tasks]
Name: "desktopicon"; Description: "{cm:TaskDesktop}"
Name: "assoc"; Description: "{cm:TaskAssoc}"
Name: "menu"; Description: "{cm:TaskMenu}"

[Files]
Source: "..\HuZip.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\engine\*"; DestDir: "{app}\engine"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\{cm:AppTitle}"; Filename: "{app}\HuZip.exe"
Name: "{autodesktop}\{cm:AppTitle}"; Filename: "{app}\HuZip.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\HuZip.exe"; Parameters: "/register"; Tasks: assoc; Flags: nowait runhidden skipifsilent; StatusMsg: "{cm:StatusReg}"
Filename: "{app}\HuZip.exe"; Parameters: "/register /quiet"; Tasks: assoc; Flags: nowait runhidden; Check: WizardSilent
Filename: "{app}\HuZip.exe"; Description: "{cm:RunNow}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\HuZip.exe"; Parameters: "/unregister"; Flags: runhidden; RunOnceId: "HuZipUnreg"
