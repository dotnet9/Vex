#ifndef AppVersion
#define AppVersion "0.1.0"
#endif

#ifndef SourceDir
#define SourceDir "..\..\artifacts\publish\win-x64\Vex"
#endif

#ifndef OutputDir
#define OutputDir "..\..\artifacts\release"
#endif

[Setup]
AppId={{7E4A2C51-93B8-4E76-9F2D-1A5C0B8D6E42}
AppName=Vex
AppVersion={#AppVersion}
AppPublisher=Dotnet9
SetupIconFile=..\..\logo.ico
AppSupportURL=https://github.com/dotnet9/Vex.Next/issues
DefaultDirName={autopf}\VexNext
DefaultGroupName=VexNext
DisableProgramGroupPage=yes
OutputDir={#OutputDir}
OutputBaseFilename=VexNext-v{#AppVersion}-win-x64-setup
Compression=lzma2/ultra64
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

PrivilegesRequired=lowest
ChangesAssociations=yes
CloseApplications=yes
RestartApplications=yes
CloseApplicationsFilter=Vex.exe
UninstallDisplayIcon={app}\Vex.exe
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinesesimplified"; MessagesFile: "Languages\ChineseSimplified.isl"

[CustomMessages]
english.OpenWithVex=Open with Vex
chinesesimplified.OpenWithVex=用 Vex 打开
english.MarkdownAssociation=Register Vex as an opening option for Markdown files
chinesesimplified.MarkdownAssociation=注册 Vex 为 Markdown 文件的打开方式候选
english.OpenFolderWithVex=Open with Vex
chinesesimplified.OpenFolderWithVex=使用Vex打开
english.ExplorerMenuTask=Add "Open with Vex" to the Explorer folder background context menu
chinesesimplified.ExplorerMenuTask=在资源管理器空白处右键菜单添加「使用Vex打开」
english.ShellIntegration=Shell integration:
chinesesimplified.ShellIntegration=外壳集成：
english.FileAssociations=File associations:
chinesesimplified.FileAssociations=文件关联：

[Registry]

Root: HKCU; Subkey: "Software\Classes\VexNext.Markdown"; ValueType: string; ValueName: ""; ValueData: "Markdown"; Flags: uninsdeletekey; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\VexNext.Markdown\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\Vex.exe"",0"; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\VexNext.Markdown\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Vex.exe"" ""%1"""; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\Applications\Vex.exe"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "Vex"; Flags: uninsdeletekey; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\Applications\Vex.exe\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\Vex.exe"",0"; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\Applications\Vex.exe\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Vex.exe"" ""%1"""; Tasks: markdownassociation
#sub RegisterMarkdownExtension
Root: HKCU; Subkey: "Software\Classes\Applications\Vex.exe\SupportedTypes"; ValueType: string; ValueName: "{#MarkdownExtension}"; ValueData: ""; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\{#MarkdownExtension}\OpenWithProgids"; ValueType: none; ValueName: "VexNext.Markdown"; Flags: uninsdeletevalue; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\{#MarkdownExtension}\shell\OpenWithVex"; ValueType: string; ValueName: ""; ValueData: "{cm:OpenWithVex}"; Flags: uninsdeletekey; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\{#MarkdownExtension}\shell\OpenWithVex"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\Vex.exe"",0"; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\{#MarkdownExtension}\shell\OpenWithVex\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Vex.exe"" ""%1"""; Tasks: markdownassociation
#endsub
#define MarkdownExtension ".md"
#emit RegisterMarkdownExtension
#define MarkdownExtension ".markdown"
#emit RegisterMarkdownExtension
#define MarkdownExtension ".mdown"
#emit RegisterMarkdownExtension
#define MarkdownExtension ".txt"
#emit RegisterMarkdownExtension

Root: HKCU; Subkey: "Software\Classes\Directory\Background\shell\OpenWithVex"; ValueType: string; ValueName: ""; ValueData: "{cm:OpenFolderWithVex}"; Flags: uninsdeletekey; Tasks: explorermenu
Root: HKCU; Subkey: "Software\Classes\Directory\Background\shell\OpenWithVex"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\Vex.exe"",0"; Tasks: explorermenu
Root: HKCU; Subkey: "Software\Classes\Directory\Background\shell\OpenWithVex\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Vex.exe"" ""%V"""; Tasks: explorermenu

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "markdownassociation"; Description: "{cm:MarkdownAssociation}"; GroupDescription: "{cm:FileAssociations}"
Name: "explorermenu"; Description: "{cm:ExplorerMenuTask}"; GroupDescription: "{cm:ShellIntegration}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\VexNext"; Filename: "{app}\Vex.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\VexNext"; Filename: "{app}\Vex.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\Vex.exe"; WorkingDir: "{app}"; Description: "{cm:LaunchProgram,Vex}"; Flags: runasoriginaluser nowait postinstall skipifsilent
