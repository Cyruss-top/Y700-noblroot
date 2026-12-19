[Setup]
AppId={{7D9B4E21-5F2B-4B9E-8C24-9A088323F003}
AppName=菠萝工具箱
AppVersion=1.0.5
AppVerName=菠萝工具箱 V1.0.5
AppPublisher=菠萝味的鱼Z
AppPublisherURL=https://github.com/Cyruss-top/Y700-noblroot
AppSupportURL=https://github.com/Cyruss-top/Y700-noblroot
AppUpdatesURL=https://github.com/Cyruss-top/Y700-noblroot
DefaultDirName={autopf}\Y700FlashTool
DefaultGroupName=菠萝工具箱
DisableDirPage=no
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ShowLanguageDialog=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\src\v3.0-winui\app.ico
UninstallDisplayIcon={app}\Y700FlashTool.exe
OutputDir=..\dist
OutputBaseFilename=菠萝工具箱_V1.0.5_Setup

[Languages]
Name: "chinesesimp"; MessagesFile: "compiler:Default.isl,ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式(&D)"; GroupDescription: "附加快捷方式："

[Files]
Source: "..\build\stage\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\菠萝工具箱"; Filename: "{app}\Y700FlashTool.exe"
Name: "{group}\卸载 菠萝工具箱"; Filename: "{uninstallexe}"
Name: "{autodesktop}\菠萝工具箱"; Filename: "{app}\Y700FlashTool.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Y700FlashTool.exe"; Description: "立即运行 菠萝工具箱"; Flags: nowait postinstall skipifsilent
