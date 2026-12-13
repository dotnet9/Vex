                                    
#define AppVersion "1.0.0"
#define CodeWFSetupFixture
#define CodeWFSetupAssetPath ".."
[Setup]
AppId=CodeWF.Installer.Verification.Only
AppName=CodeWF Installer Fixture
AppVersion={#AppVersion}
DefaultDirName=     \CodeWF.Installer.Fixture
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
Uninstallable=no
CreateUninstallRegKey=no
OutputBaseFilename=CodeWF.Installer.Fixture
WizardStyle=modern
LicenseFile=..\..\..\LICENSE
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinesesimplified"; MessagesFile: "..\..\Languages\ChineseSimplified.isl"
[Files]
Source: "..\..\..\LICENSE"; DestDir: "     "
[Tasks]
Name: "desktopicon"; Description: "                      "; GroupDescription: "                    "; Flags: unchecked
#include "..\CodeWF.Setup.iss"
#include "Fixture.Progress.iss"
