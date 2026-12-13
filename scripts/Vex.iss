                  
                                                  

#ifndef AppVersion
#define AppVersion "0.0.0"
#endif

#ifndef SourceDir
#define SourceDir "..\artifacts\publish\win-x64\Vex"
#endif

#ifndef OutputDir
#define OutputDir "..\artifacts\release"
#endif

[Setup]
LicenseFile=..\LICENSE
AppId={                                      
AppName=Vex
AppVersion={#AppVersion}
AppPublisher=CodeWF
SetupIconFile=..\logo.ico
AppSupportURL=https:                               
DefaultDirName=        \Vex
DefaultGroupName=Vex
DisableProgramGroupPage=yes
OutputDir={#OutputDir}
OutputBaseFilename=Vex-v{#AppVersion}-win-x64-setup
Compression=lzma2/ultra64
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
                                       
PrivilegesRequired=lowest
ChangesAssociations=yes
CloseApplications=yes
RestartApplications=yes
CloseApplicationsFilter=Vex.exe
UninstallDisplayIcon=     \Vex.exe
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
                                 
Root: HKCU; Subkey: "Software\Classes\Vex.Markdown"; ValueType: string; ValueName: ""; ValueData: "Markdown"; Flags: uninsdeletekey; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\Vex.Markdown\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """     \Vex.exe"",0"; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\Vex.Markdown\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """     \Vex.exe"" ""%1"""; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\Applications\Vex.exe"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "Vex"; Flags: uninsdeletekey; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\Applications\Vex.exe\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """     \Vex.exe"",0"; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\Applications\Vex.exe\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """     \Vex.exe"" ""%1"""; Tasks: markdownassociation
#sub RegisterMarkdownExtension
Root: HKCU; Subkey: "Software\Classes\Applications\Vex.exe\SupportedTypes"; ValueType: string; ValueName: "{#MarkdownExtension}"; ValueData: ""; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\{#MarkdownExtension}\OpenWithProgids"; ValueType: none; ValueName: "Vex.Markdown"; Flags: uninsdeletevalue; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\{#MarkdownExtension}\shell\OpenWithVex"; ValueType: string; ValueName: ""; ValueData: "                "; Flags: uninsdeletekey; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\{#MarkdownExtension}\shell\OpenWithVex"; ValueType: string; ValueName: "Icon"; ValueData: """     \Vex.exe"",0"; Tasks: markdownassociation
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\{#MarkdownExtension}\shell\OpenWithVex\command"; ValueType: string; ValueName: ""; ValueData: """     \Vex.exe"" ""%1"""; Tasks: markdownassociation
#endsub
#define MarkdownExtension ".md"
#emit RegisterMarkdownExtension
#define MarkdownExtension ".markdown"
#emit RegisterMarkdownExtension
#define MarkdownExtension ".mdown"
#emit RegisterMarkdownExtension

                                        
                                                       
Root: HKCU; Subkey: "Software\Classes\Directory\Background\shell\OpenWithVex"; ValueType: string; ValueName: ""; ValueData: "                      "; Flags: uninsdeletekey; Tasks: explorermenu
Root: HKCU; Subkey: "Software\Classes\Directory\Background\shell\OpenWithVex"; ValueType: string; ValueName: "Icon"; ValueData: """     \Vex.exe"",0"; Tasks: explorermenu
Root: HKCU; Subkey: "Software\Classes\Directory\Background\shell\OpenWithVex\command"; ValueType: string; ValueName: ""; ValueData: """     \Vex.exe"" ""%V"""; Tasks: explorermenu

[Tasks]
Name: "desktopicon"; Description: "                      "; GroupDescription: "                    "; Flags: unchecked
Name: "markdownassociation"; Description: "                        "; GroupDescription: "                     "
Name: "explorermenu"; Description: "                     "; GroupDescription: "                     "

[Files]
Source: "{#SourceDir}\*"; DestDir: "     "; Excludes: "*.pdb,Vex.dll.config,Vex.exe.config"; Flags: ignoreversion recursesubdirs createallsubdirs
                                
Source: "{#SourceDir}\Vex.dll.config"; DestDir: "     "; Flags: onlyifdoesntexist uninsneveruninstall skipifsourcedoesntexist

[Icons]
Name: "              \Vex"; Filename: "     \Vex.exe"; WorkingDir: "     "
Name: "             \Vex"; Filename: "     \Vex.exe"; WorkingDir: "     "; Tasks: desktopicon

[Run]
                                                                                          
                                                                                     
                                                                                            
Filename: "     \Vex.exe"; WorkingDir: "     "; Description: "                      "; Flags: runasoriginaluser nowait postinstall skipifsilent

#include "installer\Vex.Setup.iss"
