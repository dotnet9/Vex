                               

                                

#ifndef VexLicensePath

#define VexLicensePath "..\LICENSE"

#endif

#define VexBrandDirectory ExtractFilePath(__PATHFILENAME__)

#define VexChangelogPath ExtractFilePath(__PATHFILENAME__) + "..\..\docs/bundle\更新日志.md"

#define VexWebsite "https://vex.codewf.com/"

[Files]

Source: "{#VexLicensePath}"; DestName: "Vex-License.txt"; Flags: dontcopy

                                  

                                    

Source: "{#VexChangelogPath}"; DestName: "Vex-Changelog.txt"; Flags: dontcopy

Source: "{#VexBrandDirectory}vex-brand-light.bmp"; Flags: dontcopy

Source: "{#VexBrandDirectory}vex-brand-dark.bmp"; Flags: dontcopy

[Setup]

AppPublisherURL={#VexWebsite}

#if VER >= EncodeVer(7,0,0)

SetupArchitecture=x86

#endif

DisableWelcomePage=no

DisableReadyPage=yes

DisableFinishedPage=no

WizardResizable=no

WizardSizePercent=100

ShowLanguageDialog=auto

LanguageDetectionMethod=uilanguage

[CustomMessages]

english.VTitle=Vex Setup

chinesesimplified.VTitle=维刻 Vex 安装

english.VSlogan=Write your thoughts. See the connections.

chinesesimplified.VSlogan=写下想法，看见脉络。

english.VWelcome=Let your ideas take shape.

chinesesimplified.VWelcome=让想法，慢慢成形。

english.VMeta=Version {#AppVersion} · Current user

chinesesimplified.VMeta=版本 {#AppVersion} · 仅为当前用户安装

english.VInstall=Install now

chinesesimplified.VInstall=立即安装

english.VCustom=Customize installation

chinesesimplified.VCustom=自定义安装选项

english.VLocation=Installation folder

chinesesimplified.VLocation=安装位置

english.VBrowse=Browse…

chinesesimplified.VBrowse=浏览…

english.VDesktop=Create a desktop shortcut

chinesesimplified.VDesktop=创建桌面快捷方式

english.VScope=Install for the current user

chinesesimplified.VScope=仅为当前用户安装

english.VAssociation=Register a Markdown opening option

chinesesimplified.VAssociation=注册 Markdown 打开方式候选

english.VLicense=Open source under MIT

chinesesimplified.VLicense=基于 MIT 协议开源

english.VLicenseTitle=MIT open source license

chinesesimplified.VLicenseTitle=MIT 开源许可

english.VAssociationHint=Keeps your default app unchanged

chinesesimplified.VAssociationHint=不改变系统默认应用

english.VInstalled=Installed · %1

chinesesimplified.VInstalled=已安装 · %1

english.VInstalledOn=Installed · %1 · installed on %2

chinesesimplified.VInstalledOn=已安装 · %1 · 安装于 %2

english.VInstalledUnknown=Installed · Version unavailable

chinesesimplified.VInstalledUnknown=已安装 · 版本未知

english.VPackage=Setup package %1

chinesesimplified.VPackage=安装包 %1

english.VReleased=%1 release

chinesesimplified.VReleased=%1 发布

english.VChangelog=View changelog

chinesesimplified.VChangelog=查看更新日志

english.VChangelogHide=Hide changelog

chinesesimplified.VChangelogHide=收起更新日志

english.VChangelogHeading=Changelog

chinesesimplified.VChangelogHeading=更新日志

english.VChangelogSince=Package %1

chinesesimplified.VChangelogSince=安装包 %1

english.VChangelogSinceInstalled=Package %1 · since %2

chinesesimplified.VChangelogSinceInstalled=安装包 %1 · %2 之后

english.VChangelogEarlier=View %1 earlier release(s)

chinesesimplified.VChangelogEarlier=查看更早 %1 个版本

english.VChangelogCollapse=Hide earlier releases

chinesesimplified.VChangelogCollapse=收起更早版本

english.VChangelogEmpty=This package carries no changelog.

chinesesimplified.VChangelogEmpty=这个安装包没有附带更新日志。

english.VRepair=Repair installation

chinesesimplified.VRepair=修复安装

english.VUpgrade=Upgrade

chinesesimplified.VUpgrade=升级

english.VContinueInstall=Install for the current user

chinesesimplified.VContinueInstall=为当前用户安装

english.VRegistrationIntro=An installation record exists. You can install for the current user.

chinesesimplified.VRegistrationIntro=检测到已有安装记录，可继续为当前用户安装。

english.VDetails=Installation details

chinesesimplified.VDetails=安装详情

english.VRemove=Uninstall

chinesesimplified.VRemove=卸载

english.VProgress=Installation progress

chinesesimplified.VProgress=安装进度

english.VCancelInstall=Cancel installation

chinesesimplified.VCancelInstall=取消安装

english.VBack=Back

chinesesimplified.VBack=返回

english.VClose=Close

chinesesimplified.VClose=关闭

english.VOpen=Open

chinesesimplified.VOpen=打开

english.VStartWriting=Start writing

chinesesimplified.VStartWriting=写点什么

english.VInstalling=Installing

chinesesimplified.VInstalling=正在安装

english.VInstallingIntro=Just a moment, then you can start writing.

chinesesimplified.VInstallingIntro=稍等片刻，即可开始写作。

english.VFinished=All set,%nlet your ideas grow.

chinesesimplified.VFinished=一切就绪，%n让想法开始生长。

english.VFinishedIntro=Your own Markdown space is ready.

chinesesimplified.VFinishedIntro=你的专属 Markdown 空间已准备完毕。

english.VRepairing=Repairing

chinesesimplified.VRepairing=正在修复

english.VUpgrading=Upgrading

chinesesimplified.VUpgrading=正在升级

english.VRepaired=All set,%nlet your ideas grow.

chinesesimplified.VRepaired=一切就绪，%n让想法开始生长。

english.VPathError=Choose an absolute local folder outside Windows and the drive root.

chinesesimplified.VPathError=请选择有效的本地绝对路径，不能使用系统目录或磁盘根目录。

english.VUninstalling=Uninstalling Vex…

chinesesimplified.VUninstalling=正在卸载 Vex…

                                     

#include "CodeWF.Setup.Maintenance.iss"

#include "Vex.Migration.iss"

#include "Vex.Update.iss"

#include "Vex.Drawing.iss"

[Code]

type

  TVPoint = record X, Y: Integer; end;

  TVRect = record Left, Top, Right, Bottom: Integer; end;

  TVCharFormat = array[0..22] of LongWord;

  TVPaint = record

    DC: LongWord; Erase: LongBool; Bounds: TVRect;

    Restore, Update: LongBool; Reserved: array[0..31] of Byte;

  end;

  TVDrawItem = record

    CtlType, CtlID, ItemID, ItemAction, ItemState: LongWord;

    ItemWindow, DC: LongWord;

    Bounds: TVRect;

    ItemData: LongWord;

  end;

function VPolygon(var Points: TVPoint; Count, Mode: Integer): LongWord;

  external 'CreatePolygonRgn@gdi32.dll stdcall';

function VRoundedRegion(Left, Top, Right, Bottom, Width, Height: Integer): LongWord;

  external 'CreateRoundRectRgn@gdi32.dll stdcall';

function VRectRegion(Left, Top, Right, Bottom: Integer): LongWord;

  external 'CreateRectRgn@gdi32.dll stdcall';

function VSystemMetric(Index: Integer): Integer;

  external 'GetSystemMetrics@user32.dll stdcall';

function VCombineRegion(Target, First, Second: LongWord; Mode: Integer): Integer;

  external 'CombineRgn@gdi32.dll stdcall';

function VSetRegion(Window, Region: LongWord; Redraw: Boolean): Integer;

  external 'SetWindowRgn@user32.dll stdcall';

function VDeleteObject(Handle: LongWord): Boolean;

  external 'DeleteObject@gdi32.dll stdcall';

function VGetLong(Window: LongWord; Index: Integer): Longint;

  external 'GetWindowLongW@user32.dll stdcall';

function VSetLong(Window: LongWord; Index: Integer; Value: Longint): Longint;

  external 'SetWindowLongW@user32.dll stdcall';

function VGetClassLong(Window: LongWord; Index: Integer): LongWord;

  external 'GetClassLongW@user32.dll stdcall';

function VProbeClassName(Window: LongWord; Buffer: String; Max: Integer): Integer;

  external 'GetClassNameW@user32.dll stdcall';

function VProbeModule(Name: String): LongWord;

  external 'GetModuleHandleW@kernel32.dll stdcall';

function VSetClassLong(Window: LongWord; Index: Integer; Value: LongWord): LongWord;

  external 'SetClassLongW@user32.dll stdcall';

function VCallProc(Previous, Window, Message, WParam, LParam: LongWord): Longint;

  external 'CallWindowProcW@user32.dll stdcall';

function VGetRect(Window: LongWord; var Bounds: TVRect): Boolean;

  external 'GetWindowRect@user32.dll stdcall';

procedure VCopyItem(var Target: TVDrawItem; Source, Size: LongWord);

  external 'RtlMoveMemory@kernel32.dll stdcall';

function VBrush(Color: LongWord): LongWord;

  external 'CreateSolidBrush@gdi32.dll stdcall';

function VFill(DC: LongWord; var Bounds: TVRect; Brush: LongWord): Integer;

  external 'FillRect@user32.dll stdcall';

function VTextColor(DC, Color: LongWord): LongWord;

  external 'SetTextColor@gdi32.dll stdcall';

function VBackgroundColor(DC, Color: LongWord): LongWord;

  external 'SetBkColor@gdi32.dll stdcall';

function VTextMode(DC: LongWord; Mode: Integer): Integer;

  external 'SetBkMode@gdi32.dll stdcall';

function VDrawText(DC: LongWord; Text: String; Length: Integer; var Bounds: TVRect; Format: LongWord): Integer;

  external 'DrawTextW@user32.dll stdcall';

function VFillRegion(DC, Region, Brush: LongWord): Boolean;

  external 'FillRgn@gdi32.dll stdcall';

function VInvalidate(Window, Rect: LongWord; Erase: Boolean): Boolean;

  external 'InvalidateRect@user32.dll stdcall';

function VRedraw(Window, Rect, Region, Flags: LongWord): Boolean;

  external 'RedrawWindow@user32.dll stdcall';

function VGetFocus: LongWord;

  external 'GetFocus@user32.dll stdcall';

function VSelectObject(DC, Obj: LongWord): LongWord;

  external 'SelectObject@gdi32.dll stdcall';

function VSaveDC(DC: LongWord): Integer;

  external 'SaveDC@gdi32.dll stdcall';

function VRestoreDC(DC: LongWord; Saved: Integer): Boolean;

  external 'RestoreDC@gdi32.dll stdcall';

function VClipRect(DC: LongWord; Left, Top, Right, Bottom: Integer): Integer;

  external 'IntersectClipRect@gdi32.dll stdcall';

function VCreateFont(Height, Width, Escapement, Orientation, Weight: Integer;

  Italic, Underline, StrikeOut, CharSet, OutPrecision, ClipPrecision, Quality, Pitch: LongWord; Face: String): LongWord;

  external 'CreateFontW@gdi32.dll stdcall';

function VCreatePen(Style, Width: Integer; Color: LongWord): LongWord;

  external 'CreatePen@gdi32.dll stdcall';

function VMove(DC: LongWord; X,Y: Integer; Previous: LongWord): Boolean;

  external 'MoveToEx@gdi32.dll stdcall';

function VLineTo(DC: LongWord; X,Y: Integer): Boolean;

  external 'LineTo@gdi32.dll stdcall';

function VSend(Window, Message, WParam, LParam: LongWord): LongWord;

  external 'SendMessageW@user32.dll stdcall';

function VParameters(Action, Parameter: LongWord; var Value: Cardinal; Update: LongWord): Boolean;

  external 'SystemParametersInfoW@user32.dll stdcall';

function VSetTimer(Window, ID, Interval, Callback: LongWord): LongWord;

  external 'SetTimer@user32.dll stdcall';

function VKillTimer(Window, ID: LongWord): Boolean;

  external 'KillTimer@user32.dll stdcall';

function VCursor(var Point: TVPoint): Boolean;

  external 'GetCursorPos@user32.dll stdcall';

function VIsWindow(Window: LongWord): Boolean;

  external 'IsWindow@user32.dll stdcall';

function VSetWindowTheme(Window: LongWord; Application, IDs: String): Integer;

  external 'SetWindowTheme@uxtheme.dll stdcall';

function VBeginPaint(Window: LongWord; var Paint: TVPaint): LongWord;

  external 'BeginPaint@user32.dll stdcall';

function VEndPaint(Window: LongWord; var Paint: TVPaint): Boolean;

  external 'EndPaint@user32.dll stdcall';

function VSendCharFormat(Window, Message, Flags: LongWord; var Format: TVCharFormat): Longint;

  external 'SendMessageW@user32.dll stdcall';

function VSendRect(Window, Message, WParam: LongWord; var Bounds: TVRect): Longint;

  external 'SendMessageW@user32.dll stdcall';

function VTickCount: LongWord;

  external 'GetTickCount@kernel32.dll stdcall';

function VProgressRatio(Value, Scale, Maximum: Integer): Integer;

  external 'MulDiv@kernel32.dll stdcall';

var

  VTitle, VName, VSlogan, VPathLabel, VScope, VPercent, VStatus, VDescription,

    VAssociationHint, VProgressLabel, VModalTitle, VInstalled, VLocation,

    VReleasedLabel, VLogTitle, VLogMeta: TLabel;

  VBack, VMark, VProgressBar: TBitmapImage;

  VProgressFrame: TBitmap;

  VCustom, VLicense, VClose, VWebsite, VLog, VLogMore, VModalBack: TNewButton;

  VLicenseMemo, VLogMemo: TRichEditViewer;

  VDesktop, VAssociation: TNewCheckBox;

  VButtons: array[0..9] of TNewButton;

  VButtonProcs: array[0..9] of LongWord;

  VButtonFonts: array[0..9] of LongWord;

  VCheckProcs: array[0..1] of LongWord;

  VCheckFont: LongWord;

  VLicenseProc, VLogProc: LongWord;

  VWheelDelta: Integer;

  VPreviousProc, VSurfaceBrush, VSoftBrush: LongWord;

  VExpanded, VInitialized, VDetailsOpen, VLicenseOpen, VRepairing: Boolean;

  VChangelogOpen, VChangelogEarlier, VChangelogLoaded: Boolean;

  VUpgradeAvailable: Boolean;

  VHover, VModalY, VWindowWidth: Integer;

  VProgressShown, VProgressTarget, VProgressFrom, VProgressPixel, VProgressPercent: Integer;

  VProgressStarted: LongWord;

  VProgressAnimated: Boolean;

  VReleaseCount, VShownCount: Integer;

  VReleaseVersions, VReleaseDates, VReleaseBodies: array[0..23] of String;

  VShownReleases: array[0..23] of Integer;

  VLogRenderedFor, VInstalledVersion: String;

  VSurface, VText, VMuted, VField, VSoft, VLine, VAccent, VBrand, VBrandText, VOnAccent, VAccentHover, VAccentSoft, VDanger: TColor;

#ifdef CodeWFSetupFixture

  VFixtureVersions: array[0..3] of String;

#endif

procedure VBounds(Control: TControl; X, Y, Width, Height: Integer);

begin

  Control.SetBounds(ScaleX(X), ScaleY(Y), ScaleX(Width), ScaleY(Height));

end;

function VRegion(Width, Height: Integer): LongWord;

begin

  Result:=VRoundedRegion(0,0,Width+1,Height+1,ScaleX(16),ScaleY(16));

end;

procedure VRound(DC: LongWord; X,Y,Width,Height,Radius: Integer; Color: TColor; Outline: Boolean);

begin

  VDrawingRound(DC,X,Y,Width,Height,Radius,Color,Outline);

end;

function VFontFace(Strong: Boolean): String;

begin

  Result:='Segoe UI';

  if Strong then Result:='Segoe UI Semibold';

  if ActiveLanguage='chinesesimplified' then Result:='Microsoft YaHei UI';

end;

procedure VFont(Font: TFont; Pixels: Integer; Strong: Boolean);

begin

  Font.Name:=VFontFace(Strong);

  if ActiveLanguage='chinesesimplified' then begin

    if Strong then Font.Style:=[fsBold] else Font.Style:=[];

  end;

  Font.Height:=-ScaleY(Pixels);

end;

function VLabel(X, Y, Width, Height, Size: Integer; Text: String): TLabel;

begin

  Result := TLabel.Create(WizardForm);

  Result.Parent := WizardForm; Result.AutoSize := False;

  Result.Transparent := True;

  Result.Caption := Text; VFont(Result.Font,Size,False);

  VBounds(Result, X, Y, Width, Height);

end;

function VButton(X, Y, Width, Height: Integer; Text: String; Handler: TNotifyEvent): TNewButton;

begin

  Result := TNewButton.Create(WizardForm); Result.Parent := WizardForm;

  Result.Caption := Text; Result.OnClick := Handler;

  VBounds(Result, X, Y, Width, Height);

end;

function VIsMaintenance: Boolean;

begin

  Result:=False;

  if CWMPage<>nil then Result:=WizardForm.CurPageID=CWMPage.ID;

end;

function VSelectedRegistration: Integer;

var I: Integer;

begin

  Result:=-1;

  if (CWMPage<>nil) and (CWMPage.SelectedValueIndex>0) then begin

    if CWMPage.SelectedValueIndex<=CWMRegistrationCount then Result:=CWMPage.SelectedValueIndex-1;

    exit;

  end;

  for I:=0 to CWMRegistrationCount-1 do

    if (CWMRepairPath<>'') and (CompareText(CWMRegistrations[I].AppPath,CWMRepairPath)=0) then begin

      Result:=I; exit;

    end;

  if CWMRegistrationCount=1 then Result:=0;

end;

                                            

                                                     

                                             

function VTrimText(const S: String): String;

var A, B: Integer;

begin

  A:=1; B:=Length(S);

  while (A<=B) and ((S[A]=#32) or (S[A]=#9) or (S[A]=#10) or (S[A]=#13)) do A:=A+1;

  while (B>=A) and ((S[B]=#32) or (S[B]=#9) or (S[B]=#10) or (S[B]=#13)) do B:=B-1;

  Result:=Copy(S,A,B-A+1);

end;

function VRegisteredVersion(Index: Integer): String;

var Path: String;

begin

  Result:='';

  if (Index<0) or (Index>=CWMRegistrationCount) then exit;

#ifdef CodeWFSetupFixture

  Result:=VFixtureVersions[Index];

#else

  RegQueryStringValue(CWMRegistrations[Index].RootKey,CWMUninstallKey,'DisplayVersion',Result);

  Result:=VTrimText(Result);

  Path:=CWMRegistrations[Index].AppPath;

  if (Result='') and (Path<>'') then GetVersionNumbersString(AddBackslash(Path)+'Vex.exe',Result);

#endif

end;

                                                        

function VVersionPart(const Source: String; var Position: Integer): Integer;

var Digits: String;

begin

  Digits:='';

  while (Position<=Length(Source)) and (Source[Position]>='0') and (Source[Position]<='9') do begin

    Digits:=Digits+Source[Position]; Position:=Position+1;

  end;

  Result:=StrToIntDef(Digits,0);

  while (Position<=Length(Source)) and

    not ((Source[Position]>='0') and (Source[Position]<='9')) do Position:=Position+1;

end;

                                            

function VIsOlder(const Left, Right: String): Boolean;

var I,J,LeftPart,RightPart: Integer;

begin

  Result:=False;

                                         

  if Left='' then exit;

  if not ((Left[1]>='0') and (Left[1]<='9')) then exit;

  I:=1; J:=1;

  while (I<=Length(Left)) or (J<=Length(Right)) do begin

    LeftPart:=VVersionPart(Left,I); RightPart:=VVersionPart(Right,J);

    if LeftPart<>RightPart then begin Result:=LeftPart<RightPart; exit; end;

  end;

end;

function VIsOlderVersion(const Installed: String): Boolean;

begin

  Result:=VIsOlder(Installed,'{#AppVersion}');

end;

                                         

function VPad2(Value: Integer): String;

begin

  Result:=IntToStr(Value);

  if Length(Result)<2 then Result:='0'+Result;

end;

function VInstalledOn(RootKey: Integer): String;

var Stamp: String; Y,M,D: Integer;

begin

  Result:='';

  #ifdef CodeWFSetupFixture

    Result:=ExpandConstant('{param:VEXINSTALLEDON|2026-10-20}');

    exit;

  #endif

  if not RegQueryStringValue(RootKey,CWMUninstallKey,'InstallDate',Stamp) then exit;

  Stamp:=VTrimText(Stamp);

  if Length(Stamp)<>8 then exit;

  Y:=StrToIntDef(Copy(Stamp,1,4),0); M:=StrToIntDef(Copy(Stamp,5,2),0); D:=StrToIntDef(Copy(Stamp,7,2),0);

  if (Y<1990) or (M<1) or (M>12) or (D<1) or (D>31) then exit;

  Result:=IntToStr(Y)+'-'+VPad2(M)+'-'+VPad2(D);

end;

                                                     

                                         

function VCharPos(const S: String; const Need: String): Integer;

var I: Integer;

begin

  Result:=0;

  for I:=1 to Length(S) do

    if Copy(S,I,Length(Need))=Need then begin Result:=I; exit; end;

end;

                                                        

procedure VAddRelease(const Header: String);

var Body, Date: String; Open, Close: Integer;

begin

  if VReleaseCount>High(VReleaseVersions) then exit;

  Body:=VTrimText(Copy(Header,5,Length(Header)));

  Open:=VCharPos(Body,'（'); Close:=VCharPos(Body,'）');

  Date:='';

  if (Open>0) and (Close>Open) then begin

    Date:=VTrimText(Copy(Body,Open+1,Close-Open-1));

    Body:=VTrimText(Copy(Body,1,Open-1));

  end;

  VReleaseVersions[VReleaseCount]:=Body;

  VReleaseDates[VReleaseCount]:=Date;

  VReleaseBodies[VReleaseCount]:='';

  VReleaseCount:=VReleaseCount+1;

end;

                                                

                                                            

                                                                    

                                                                         

                                                           

                                                    

                                                                   

                                 

                                                

                                                       

                                                     

                                                    

                                                                    

                                                             

                                                                    

                                                

                                                       

                                                     

                                                      

                                                                    

                                                             

                                                                 

function VChangelogEmbedded: String;

begin
Result:=#65279+'# '+#26356+#26032+#26085+#24535+#65288+#32500+#21051+' Vex'+#65289+#10+#10+#10+#10+'## V3.0.3.4'+#65288+'2027-01-02'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25903+#25345+#25171+#24320+' txt / html / docx '+#24182+#19968+#38190+#36716+#20026+' Markdown '+#25910+#32534+#65306+#36716+#25442+#21518+#30340+#25991+#26723+#19982+#22270+#29255+#38468+#20214+#33853+#22312+#21407+#25991+#20214+#26049+#65292+#21487+#30452+#25509+#36827+#20837+#25490+#29256+#19982+#23548+#20986+#27969+#31243+#65307+#21629+#20196+#34892+' convert '+#21516+#27493+#25903+#25345+' docx '+#36755+#20837+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#23548+#20986+#32467+#26524+#23545+#40784+#24212+#29992+#20869+#28210+#26579+#65306+#25490+#29256+#20027+#39064+#12289+#20195+#30721+#39640+#20142+#12289+'Mermaid '+#22270+#34920+#19982+#25968+#23398+#20844+#24335+#36827+#20837+' EPUB'+#12289+'HTML '+#19982+' PDF'+#65292+'EPUB '+#30446+#24405+#26465+#30446+#21487+#28857+#20987+#36339+#36716+#21040+#23545+#24212+#31456+#33410+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#33756+#21333+#24555+#25463+#38190+#26631+#31614+#36319+#38543+#25913+#32465+#23454+#26102+#21047+#26032+#65292;

Result:=Result+#20840+#37096+#32534+#36753+#31867+#24555+#25463+#38190+#32435+#20837+#20914+#31361+#26816+#27979+#65292+#35774+#32622+#39029+#24555+#25463+#38190+#21015+#34920+#36880+#34892+#29420+#31435+#26657+#39564+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-EPUB '+#35206+#30422+#24050+#23384+#22312+#25991+#20214+#19981+#20877+#25253+#38169+#65307+#29256+#26412+#23545+#27604+#23545+#35805+#26694+#24046+#24322+#36229+#36807+' 400 '+#34892+#26102+#32473+#20986+#25130+#26029+#25552+#31034+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-wiki '+#38142+#25509+#19981+#20877+#25226+#20195+#30721+#22359+#20869+#23481+#35823+#36716+#25104+#38142+#25509+#65292+#36234+#30028+#19982+#19981+#23384+#22312+#30340+#30446+#26631+#32473+#20986+#26126+#30830+#25552+#31034+#65292+#26410+#20445+#23384+#20462+#25913+#26102+#20808+#35810+#38382+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-GBK / GB2312 '+#32534+#30721+#30340+#32593+#39029+#23548+#20837+#19981+#20877+#20081+#30721+#65292+#24555+#25463+#31508+#35760+#33609+#31295+#22312+#20851+#38381+#31383+#21475+#21518+#20445+#30041+#65292+#25171+#24320+#32570+#22833+#25991+#20214+#26174+#31034+#29366+#24577+#25552+#31034+#32780+#38750+#25253;

Result:=Result+#38169+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#30028+#38754+#26694+#26550+#19982+#20381+#36182+#32452+#20214+#21319+#32423+#65288+'AwAUI 0.4.2 '+#23478+#26063+#65289+#65292+#20860+#23481+#26032+#29256+#25490+#29256+#33021+#21147+#12290+#10+#10+#10+#10+'## V3.0.3.3'+#65288+'2026-12-30'+#65289+#10+#10+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#26631+#39064+#26639+#24674+#22797+#25302+#21160+#65306+'Windows Server 2022 RDP '+#19979+#26631+#39064+#26639+#25302+#19981+#21160+#12289+#21452+#20987+#26368+#22823+#21270+#19981+#29983+#25928+#30340+#38382+#39064+#20462+#22797+#65292+#25972+#26465+#26631+#39064+#26639+#22343+#21487+#25302+#21160+#65292+#26368+#22823+#21270+#26102+#25353+#20303+#25302+#21160+#21363+#26102+#36824+#21407+#24182+#36830+#32493+#36319+#25163+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#12300+#31435+#21363+#21319+#32423+#12301+#30452+#25509+#24320+#22987+#19979+#36733+#65306+#19981+#20877+#24377+#20986+#20445+#23384+#20301+#32622+#23545+#35805+#26694+#65292+#23433+#35013+#21253+#33258+#21160+#23384+#20837+#24212+#29992+#26356+#26032+#30446+#24405+#24182+#28165+#29702+#26087+#23433+#35013+#21253+#65292+#19979+#36733+#23436+#25104;

Result:=Result+#26657+#39564+#21518+#33258+#21160+#36827+#20837+#23433+#35013+#65292+#23433+#35013+#23436+#25104+#33258+#21160+#37325+#21551+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#38405+#35835+#35270+#22270+#28378+#21160+#21345+#39039+#65306+#21547+#34920+#26684+#30340+#25991+#26723+#19981+#20877+#35302+#21457+#25345+#32493+#37325+#25490+#65292+#28378+#36718+#22312+#25991+#26723+#26411+#23614+#31354+#21306+#19982+#20004+#20391+#30041+#30333+#21516+#26679+#29983+#25928+#65292+#24182+#38450+#25252+#24322+#24120+#28378+#21160+#20301+#32622+#12290+#10+#10+#10+#10+'## V3.0.3.0'+#65288+'2026-12-30'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-AI '+#20250+#35805+#37325+#25490+#20026+' ZCode '+#24335+#36755+#20837+#21306+#65306+#36755+#20837+#26694+#38138+#28385+#23485+#24230+#65292+#26435+#38480+#23618+#32423+#12289+#27169+#22411+#36873+#25321+#19982+#21457+#36865+#25353+#38062+#27785+#20837+#19979+#26041+#24037+#20855+#34892+#65292+#22238+#36710+#30452+#25509+#21457+#36865+#65288+'Shift+Enter '+#25442+#34892+#65289+#65292+#22278+#24418+#21457+#36865+#25353+#38062+#31354+#25991+#26412+#26102+#21322+#36879+#26126+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-AI ';

Result:=Result+#25191+#34892+#22235+#26723+#26435+#38480+#23618+#32423+#65306+#35745+#21010+#27169+#24335+#12289+#21464+#26356+#21069+#30830+#35748+#12289+#33258+#20027+#27169+#24335+#19982+#23436+#20840+#35775+#38382+#65292+#38543+#37197+#32622+#25345+#20037+#21270+#65307+#35745+#21010+#27169+#24335+#20808+#20986+#20998+#27493+#35745+#21010+#20877+#25191+#34892+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#20559+#22909+#35774+#32622+#21319+#32423+#20026+#29420+#31435+#21407+#29983+#31383+#21475+#65306+#21333+#23454+#20363+#12289+#26631+#39064+#26639+#25302+#21160+#12289+#28145+#27973+#33394+#19982+#37197+#33394+#23454+#26102+#36319+#38543+#65292+#19981+#20877+#34987+' AI '+#24748+#28014+#31383+#36974+#25377+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-AI '+#35774+#32622+#39029+#12300+#24555+#36895+#28155+#21152+#39044+#35774+#12301+#65306+'DeepSeek'+#12289+'GLM'+#12289+'Kimi'+#12289+'Qwen'+#12289+'OpenAI'+#12289+'Ollama '+#19982+' LM Studio '+#19968+#38190+#39044+#22635+#65292+#27979+#35797+#36830+#25509+#25104+#21151+#33258+#21160+#28608+#27963+#39318+#20010+#21551+#29992+#27169+#22411+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-AI '+#23458+#25143+#31471+#25903+#25345;

Result:=Result+#25289+#21462+' /models '+#27169+#22411+#21015+#34920+#65288+#22320+#22336+#35268+#33539+#21270+#65289+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#35774+#32622+#25991+#20214+#35835+#21462+#22833+#36133+#19981+#20877+#38745+#40664+#28165+#31354+#37197+#32622+#65306+#30636+#26102+#22833+#36133+#33258+#21160+#37325+#35797+#65292+#25439+#22351+#25991+#20214+#38548+#31163+#22791+#20221+#24182+#35760+#24405+#21578+#35686+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#38405+#35835+#35270+#22270+#19981+#20877+#32852+#21160+#25910+#36215+#25991+#20214+#21015+#34920+#65292+#21015+#34920+#26174+#38544+#23436+#20840+#30001+#29992+#25143+#25511+#21046+#24182+#25345+#20037+#21270+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-AI '+#27169+#22411+#34892+#24320+#20851+#26679+#24335+#29983+#25928+#65292+#31163+#32447+#29366+#24577+#19981+#20877+#24377+#20986+#12300+#26356+#26032+#12301+#25552+#31034+#65292+#26410+#37197+#32622+#25552+#31034+#20934+#30830+#21453+#26144+#24403+#21069+#27169+#22411+#29366+#24577+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#27169+#22411+#19979+#25289+#25913+#20026+#23500+#33756+#21333+#65288+#22270+#26631+#12289+#21517+#31216+#12289;

Result:=Result+#20379+#24212+#21830+#25551+#36848+#19982+#24403+#21069+#21246+#36873+#65289+#65292+'AI '+#20027+#39064+#24847+#22270+#35789+#25193+#23637+#30333+#33394+'/'+#20142+#33394+#31561+#35828+#27861+#65292+#19978+#19979+#25991+#33258+#21160+#36319+#38543+#36873+#21306+#24182+#26631+#27880+#26469+#28304+#12290+#10+#10+#10+#10+'## V3.0.2.0'+#65288+'2026-12-29'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-Windows 7 x64 '+#20860+#23481+#24674+#22797+#65306+'VC-LTL + YY-Thunks '+#38142+#25509+#26399+#27880+#20837+#65292+#21457+#24067+#24102+' Win7 '+#23548+#20837+#34920+#38376+#31105+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-Windows/Linux/macOS '+#32511+#33394+#21387+#32553+#21253+#28151+#20837+' .pdb/.dbg '+#35843+#35797+#31526+#21495+#25991+#20214+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#25991+#20214+#26641+#23637+#24320+#30446+#24405+#30340+#39318+#23618+#23376+#39033+#32553+#36827+#23545+#40784+#21407+#22411+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-Windows 10/Server '+#31561+#26080+' DWM '+#25551+#36793+#31995+#32479+#19978+#31383+#20307+#26080+#36793+#26694+#65307+#26631+#39064+#26639+#25302+#21160+#19982+#21452+#20987+#22686+#21152;

Result:=Result+#26174+#24335+#20828+#24213+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#22806+#37096+#20462+#25913+#26816+#27979+#65306+#26410+#32534+#36753+#30340+#25991+#26723+#38745+#40664+#36733+#20837+#26032+#20869+#23481+#65292+#20165+#22312+#23384+#22312+#26410+#20445+#23384+#20462+#25913+#26102+#24377+#20986+#27604+#36739+#23545+#35805+#26694+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-Linux '+#26500+#24314+#24213+#24231+#23545+#40784+' Debian 11'+#65288+'glibc 2.31'+#65289+#65292+#20135+#29289+#37325+#26032+#35206+#30422+' Ubuntu 20.04 '+#31561+#26087+#21457+#34892+#29256+#12290+#10+#10+#10+#10+'## V3.0.1.0'+#65288+'2026-12-28'+#65289+#10+#10+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#26368+#22823+#21270+#20851+#38381+#31243+#24207+#21518+#37325+#21551+#65292+#31383+#21475+#24038+'/'+#19978+#36793+#32536+#38706+#20986+#26700+#38754+#30340+#32541+#38553+#65288+#24674+#22797+#26102+#35823+#23545+#24050+#26368+#22823+#21270+#31383+#21475+#20570+#23631+#20869+#38067+#20301+#65289+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#26816+#26597+#26356+#26032+#25253+#12300+#19979+#36733+#22833+#36133+' HTTP 403'+#12301+#65306+#26816+#26597+#31471+#28857+#25913;

Result:=Result+#36208+' releases '+#37325+#23450+#21521+#65292+#19981+#20877+#21463+#21311+#21517+#37197+#39069+#38480+#21046+#65292+#22833+#36133+#25991+#26696+#19981+#20877+#20018+#21488+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20851+#20110+#23545+#35805+#26694+#21491+#19978+#35282+#20851+#38381+#25353+#38062+#26174+#31034+#20026+#30333+#33394+#33647+#20024+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#35774+#32622+#22270+#29255+'/'+#23548+#20986+#39029+#22810+#20010+#24320+#20851+#28210+#26579+#25104+#12300+#24320+'/'+#20851+#12301+#25991+#23383+#25353+#38062+#65288+#28369+#22359+#20002+#22833+#65289+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#38405+#35835+#34920+#26684+#25991+#23383+#27604+#27491+#25991+#23567+#19968+#21495+#65292+#29616+#19982+#27491+#25991+#21516+#22823+#65288+#21521+' Typora '+#38752+#40784+#65289+#65292+#21407+#22411+#21516+#27493+#35843+#25972+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20179+#24211+#20197+' CRLF '+#26816+#20986+#26102+#26356+#26032+#26085+#24535+#35299+#26512+#20026+#31354+#12289+#26356+#26032+#28165+#21333+#31354+#30333+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20851+#20110+#19982+#35768+#21487;

Result:=Result+#23545+#35805+#26694+#32452+#20214+#21629+#21517+#24674+#22797+#20026+' AwAUI / AwA.Arc'+#65292+#24182+#20462+#22797+#35768+#21487+#28165+#21333+#28210+#26579+#35064+#38190+#21517+#30340+#38382+#39064+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26356+#26032+#26085+#24535+#22810+#35821+#35328+#65306+#31616+#20307+#20013+#25991+'/'+#32321+#20307+#20013+#25991+'/'+#33521+#25991+'/'+#26085+#25991+#22235+#20221+#38543+#30028+#38754+#35821+#35328+#20999+#25442+#65292+#26631+#35760+#35789+#27719+#36827+#20837+#35821+#35328+#36164+#28304+#65292+#25193+#23637+#26032+#35821+#35328+#26080+#38656+#25913+#20195+#30721+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-'+#26816+#26597+#26356+#26032+#31383+#25913+#20026+#24212+#29992+#20869+#28014+#23618+#24418+#24577+#65288+'36px '+#26631+#39064+#26639+'+'+#32454+#32447+#20851+#38381+#38062+#65289+#65292+#19979+#36733+#20013+#20851+#38381+#19981+#25171+#26029+#19979+#36733+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-'+#35774+#32622+#23545+#35805+#26694+#19971+#20010+#26631+#31614+#39029+#36880+#39033+#23545+#40784+#21407+#22411+#65306+#22270+#29255+#31896+#36148+#19977+#36873+#32452+#12289+'MCP '+#37197+#32622+' JSON ';

Result:=Result+#39640+#20142+#12289+#19979+#25289+#19981+#20877+#35009+#23383+#65292+#24182+#31934+#31616+#21508+#39029+#20887+#20313+#25511+#20214+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-Git '+#39030+#33756+#21333+#25910+#25947+#20026+#21407+#22411+' 9 '+#39033+#65307+#22806+#37096+#32534+#36753+#22120+#25506+#27979+#34917+' Trae CN/Qoder/Rider'+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-'+#38405+#35835+#24037+#20855+#26639+#12300+#21047+#26032+#36828+#31243+#22270+#29255+#12301+#25353+#38062+#31227+#38500+#65292+#21151+#33021+#31227+#33267+#22270+#29255+#22359+#21491+#38190+#33756+#21333+#19982+#21629+#20196+#38754+#26495+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-'+#20219+#21153+#26639+#22270+#26631+#25913+#29992+' AwAUI '+#23448+#26041+' Window.Icon API'+#65288+#26367+#25442+' Win32 P/Invoke'+#65292+#36328+#24179+#21488+#29983+#25928+#65289+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-'+#20381+#36182+#21319+#32423+#65306+'AwAUI 0.3.28'+#12289+'AwA.Arc 0.3.11'+#12289+'PdfPig/ReverseMarkdown '+#31561+#36319+#36827+#26368+#26032+#12290+#10+#10+#10+#10+'## V3.0.0.9'+#65288+'2026-12-27'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#22359+#33756;

Result:=Result+#21333+#23186+#20307+#21160+#20316+#34917+#40784+#65306+#22270+#29255+'/'+#20844+#24335+'/'+#22270+#34920+#21487+#39044+#35272+#25918+#22823+#65288+'Esc '+#19982+#28857+#20987+#36974+#32617+#20851+#38381+#65289+#65292+#25903+#25345+#26367+#25442+#22270+#29255+#12289+#20462+#25913+#25551+#36848+#12289+#32534+#36753+#38142+#25509+#12289+#23637+#24320+#28304+#30721+#19982+#39044+#35272+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#32534+#36753+#21160+#20316+#20998+#21457+#65306+#21629+#20196+#38754+#26495+#19982+#31995+#32479+#33756+#21333+#30340+#21098+#20999+'/'+#22797+#21046+'/'+#31896+#36148+'/'+#20840+#36873+#25353+#28966+#28857+#30446+#26631+#29983+#25928+#65288+#36755+#20837+#26694+#12289+#28304+#30721+#32534+#36753+#22120+#12289+#38405+#35835+#36873+#21306+#65289+#65292+#28966+#28857+#19981+#22312+#21487+#32534+#36753+#30446+#26631+#26102+#33258+#21160+#38544+#34255+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#20559+#22909+#39029+#12300+#32534+#36753+#21306+#23383+#20307+#12301+#19977+#36873+#65288+#31995+#32479+#40664+#35748+'/'+#34924+#32447+'/'+#31561+#23485+#65289+#24182+#30495+#23454+#20316+#29992+#20110+#28304+#30721+#32534+#36753+#22120+#65307;

Result:=Result+'MCP '+#35775+#38382+#20196+#29260+#25913+#25513+#30721+#36755+#20837+#65292+#25903+#25345+#26174+#31034+'/'+#38544+#34255+#19982+#37325+#26032+#29983+#25104+#65307+#26032+#22686+#12300+#25171+#24320+#24212+#29992+#25968+#25454+#30446+#24405+#12301+#25353+#38062+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#22806+#37096+#32534+#36753+#22120+#33258+#21160+#25506+#27979+#65306+#25195+#25551+' PATH/vswhere/JetBrains Toolbox '+#20013+#30340+' VS Code'+#12289+'Trae'+#12289+'Visual Studio'+#12289+'IDEA '+#24182+#39044+#22635+#19979+#25289+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#24037+#20855+#26639+#12300+#22270+#29255+#12301+#19982+#21629+#20196+#38754+#26495+#25554+#20837+#22270+#29255+#22343+#24377+#25991+#20214+#36873+#25321+#65292+#25353+#20559+#22909+#22797+#21046+#20837+#36164+#28304+#30446+#24405+#24182+#25554+#20837+#30456+#23545+#38142+#25509+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#31364+#31383+#19979+#22823+#32434+#33258+#21160+#36716+#20026+#28014+#23618+#65288+'Esc '+#19982+#28857+#20987+#27491+#25991+#20851+#38381+#65289+#65307+#20998+#38548+#26465+#25903+#25345+' Ctrl+'+#26041+#21521+#38190+'/Home/End '+#38190+#30424+#24494+#35843;

Result:=Result+#24182+#25353+#24067+#23616+#25345+#20037+#21270+#65307+#25918+#26144+#23548+#22270+#32553+#25918+#25918+#24320+#33267+' 15%'+#65374+'300%'+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#28304+#30721+#32534+#36753+#22120+' Ctrl+Click '+#25171+#24320+#20809+#26631+#22788+#38142+#25509+#24182+#25903+#25345+#24748+#20572+#25552+#31034+#65307+'Git '+#21464+#26356+#34892+#21491+#38190+#26032+#22686+#12300+#28155+#21152+#21040+' .gitignore'+#12301+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#33258+#23450+#20041+#37197+#33394+#25903+#25345+#25551+#36848+#22791+#27880+#19982+#23545+#27604+#24230+#23457+#35745+#25253+#21578+#65288+#38382+#39064+#28165+#21333+#36880+#26465+#26174+#31034+#12289+#38543+#36755+#20837+#21047+#26032+#65289+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#23849+#28291+#35760+#24405+#23436+#21892+#65306+#26410+#25429+#33719+#24322+#24120+#20889+#20837+#25968+#25454+#30446+#24405+' crash '+#23376+#30446+#24405+#65288+#24322+#24120+#20840+#25991+'/'+#29256+#26412+'/'+#31995+#32479+'/'+#26102+#38388+#65292+#20445+#30041+#26368+#36817+' 10 '+#20221+#65289+#65292+#38750+#33268+#21629+#23849+#28291+#32463+#29366+#24577+#26639+#25552+#31034;

Result:=Result+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#38405+#35835+'/'+#23548+#22270+#21487+#20998+#31163+#21040+#29420+#31435+#31383+#21475+#24182+#19982+#20027+#31383+#20849+#20139+#21516+#19968+#20221+#21407+#25991+#65288+#24213+#23618+#33021+#21147+#65292+#20837+#21475+#21518+#32493+#24320+#25918+#65289+#65307+#12300+#25171+#24320+#28436+#31034+#25991+#26723+#12301+#25913+#20026+#24212+#29992+#20869+#25171+#24320+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#25968+#23398+#20844+#24335+#28210+#26579+#22522+#32447+#65306+#34892+#20869+#20844+#24335+#19978+#28014+#12289+#22359+#32423+#20844+#24335+#39030+#37096+#34987+#35009+#30340+#38382+#39064+#20462+#27491+#65307+'HTML/PNG/PDF/Word '+#22235+#26684+#24335+#23548+#20986+#20844+#24335+#19982+#39044+#35272+#28210+#26579+#19968+#33268+#65288+'HTML '+#20869+#32852+#33258+#21253+#21547+' SVG'+#65289+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-MCP '+#23458+#25143+#31471+' stdio '+#37197+#32622+#22312+' Linux/macOS '+#29983+#25104+#38169+#35823+#30340+#21487+#25191+#34892+#25991+#20214+#21517+#65292+#29616+#25353+#24179+#21488+#32473+#20986+#30495+#23454+#36335+#24452+#12290+#10+#10+'- '+#127912+'['+#20248+#21270;

Result:=Result+']-'+#21407+#22411+#20687+#32032+#23545+#40784+#20004+#36718+' 20 '+#25209+#65306+'41 '+#22330+#26223+' '+#215+' '+#21452+#20027+#39064+#20840+#37096+#22330+#26223+#25187+#23383+#20307+#23481+#24046+' '+#8805+'98.03'+#65288+#27973+#33394+#22343+#20540+' 99.14'+#12289+#28145+#33394+' 99.01'+#65289+#65292+#35206+#30422+#38405+#35835+#34920+#26684+#19982+#22359+#38388+#36317+#12289+#28304+#30721+#26639+#12289+#29366+#24577+#26639+#12289+#26631+#39064+#26639+#33756+#21333+#12289+#23545+#35805+#26694+#23478+#26063+#12289+#22806+#35266+#19982+#23548+#22270+#24377+#23618+#12289+#21363+#26102+#32534+#36753+#12289+#25991+#20214+#20391+#26639+#12289+'Git '+#38754+#26495+#65288+#25552+#20132+#26694+'/diff '+#30528+#33394+'/'+#20998+#25903+#19979+#25289+#65289+#12289+#23567+#31383+#22771+#23618+#31561+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-'+#38405+#35835+#21306+#38142+#25509+#33394+#12289+#34920+#22836+#24213+#33394+#19982+#20219+#21153+#26694+#36319+#38543+#24403+#21069+#20027+#39064+#37197+#33394+#65307+#21363+#26102+#32534+#36753+#25552+#31034+#26465+#34892+#36317+#23545+#40784+#21407+#22411+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-'+#31995+#32479+#33756;

Result:=Result+#21333+#21246+#36873+#24577+#19982+#26368+#36817+#25991+#20214+#21015+#34920+#23454+#26102+#21047+#26032+#65292+#35821+#35328+#20999+#25442+#21363+#26102+#29983+#25928+#65292+#26080+#38656+#37325+#21551+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-'+#24555+#25463+#38190+#25552+#31034+#25353+#24179+#21488+#26174+#31034+' '+#8984+'/Ctrl'+#65307+#12300+#24110+#21161+#12301+#25991+#26723+#36801+#20837+' MCP '+#25509+#21475+#19982+#21629+#20196+#34892+#35828+#26126+#65292+#24555+#36895+#24320+#22987+#38142+#25509+#20840+#37096+#25351+#21521+#26412+#20179+#12290+#10+#10+#10+#10+'## V3.0.0.8'+#65288+'2026-12-26'+#65289+#10+#10+#10+#10+'- '+#127912+'['+#20248+#21270+']-Git '+#33756+#21333+#24120+#39547+#23545+#40784+#21407+#22411+#65306+#26410+#24320+#25991+#20214+#22841+#19982+#26410+#24314+#20179+#24211+#26102+#33756+#21333+#20445+#25345+#21487+#35265+#65292+#20179+#24211+#21160+#20316+#25353+#29366+#24577+#32622+#28784+#65292+#26410+#24314+#24211+#24577+#21487+#30452+#25509+#36827+#20837+#36828+#31243+#35774+#32622+#65307+#38754+#26495+#20851+#38381+#26102+#33756+#21333+#21160+#20316+#29031+#24120+#25191+#34892+#12290+#10+#10+#10+#10+'## V3.0.0.7'+#65288+'2026-12-19';

Result:=Result+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#23548+#20986+#22833+#36133+#38169+#35823+#24377+#31383+#65306+#22833+#36133+#21407+#22240+#21487+#23637+#24320+#26597+#30475+#23436+#25972+#35814+#24773+#24182+#19968+#38190+#22797+#21046+#65292+#23450+#20301+#25991+#20214+#21344+#29992+#19982+#26435+#38480+#38382+#39064+#26356+#30452+#25509+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25991+#26723+#19982+#20445+#23384+#29366+#24577+#38754+#26495+#65306+#28857+#20987+#26631+#39064+#26639+#25991+#26723+#21517+#21363+#21487+#26597+#30475+#24403+#21069+#25991+#20214+#12289+#20445+#23384+#20301+#32622+#12289+#20445+#23384+#29366+#24577+#12289+#26368+#36817+#20445+#23384+#19982+#24674+#22797+#33609+#31295+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#32769+#29256+#26412+#26080+#32541+#21319+#32423+#65306+#24212+#29992+#20869+#26356+#26032+#28304+#20999+#25442+#33267+#27491+#24335+#20179+#24211+#65292+'2.x'+#65288+'Avalonia '+#29256+#65289+#21487+#30452+#25509+#21319+#32423+#21040+' 3.x'+#65307+#35774+#32622+#25991+#20214+#21517+#12289+#26684+#24335+#12289+#36335+#24452+#19977+#19981+#21464+#65292+#20027+#39064+'/'+#35821+#35328+'/'+#25490+#29256+'/';

Result:=Result+#23494+#24230+'/'+#31383+#21475+'/Git/MCP '+#37197+#32622+#21319+#32423+#21518+#33258+#21160+#29983+#25928+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26368+#36817+#25991+#20214+#19982+#26368+#36817+#25991+#20214+#22841+#20174+#26087+#29256+#25968+#25454+#30446+#24405+#21482+#35835+#23548+#20837+#19968+#27425+#65292+#26087+#25991+#20214+#20445+#30041+#19981+#21160+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#26087+#29256+#33258+#23450+#20041+#35843+#33394+#26495+#19982+#33258+#23450+#20041+#25490+#29256+#25353+#21407+#26377+#26684+#24335+#35835+#20889+#65288+'11/9 '+#23383+#27573+#26684+#24335+#65289+#65292+#21319+#32423+#21518+#33258+#23450+#20041+#20027+#39064+#19981+#20002+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-'+#26412+#22320+#25968+#25454+#30446+#24405+#32479+#19968+#20026+' %LOCALAPPDATA%\Vex'+#65288+#35774+#32622+'/'+#26368+#36817+#39033+'/'+#33609+#31295+'/'+#26085+#24535+'/'+#23849+#28291+#35760+#24405+'/'+#27169+#26495+'/MCP '+#23457+#35745+#65289+#65292+#19981+#20877+#20135+#29983+#24182+#34892+#30446+#24405+#65307+#21333+#23454+#20363+#31649+#36947+#26356+#21517+#19982+#26087+#29256+#38548+#31163+#12290+#10+#10+'- '+#127912+'[';

Result:=Result+#20248+#21270+']-'+#25991+#20214+#33756+#21333+#23545+#40784+#21407+#22411+#26465+#30446+#65306+#12300+#22797+#21046+' Markdown'+#12301+#33258+#33756+#21333+#31227+#33267+#21629+#20196+#38754+#26495+#65307+#20391+#26639+#23485+#24230+#24674+#22797+#21407+#22411+#26631+#20934+#65307+#26356+#26032+#25552+#31034+#20301+#32622+#36148+#36817+#21407+#22411+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#21363+#26102+#32534+#36753+#36328+#22359+#25302+#36873+#65306+#32534+#36753+#27169+#24335+#19979+#21487+#36328+#22359+#25302+#36873+#24182+#22797+#21046+#36830+#32493+' Markdown'+#65307+#36873+#21306+#19982+#36880+#22359+#32534+#36753+#20114+#26021+#65292+'Esc '+#28165+#38500+#36873+#21306+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26032+#25163+#24341+#23548+#20845+#24149+#21095+#26412+#65306+#21363+#26102+#32534+#36753+#12289+#22823+#32434+#19982+#23548+#22270+#12289+#25490+#29256+#12289+'Mermaid'+#12289+#28436+#31034+#12289+#20445+#23384+#19982+#20998+#20139+#65292+#25353+#30495+#23454+#25805+#20316+#23436+#25104+#25512+#36827+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-'+#20851+#20110+#23545+#35805+#26694+#19982+#24110+#21161+#33756+#21333+#23545+#40784;

Result:=Result+#21407+#22411+#65306+'Logo'+#12289+#20013+#25991+#21517+#12289+#21475+#21495+#12289+#29256+#26412+#24509+#31456+#65288+#30452+#36798+#21457+#24067+#39029+#65289+#12289+#32534+#35793+#26102+#38388+#12289+#35768+#21487+#19982+#38142+#25509+#34892+#12289+#29256+#26435+#39029+#33050+#65307+#24110+#21161+#33756+#21333+#26032+#22686+#26816+#26597+#26356+#26032+#12289+#23448+#26041+#32593+#31449+#12289+#21453+#39304+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-'+#26597+#25214+#21453+#39304+#65306+#26080+#21305+#37197+#26174+#31034+#12300+#24403+#21069+#27491+#25991+#26080+#21305+#37197+#12301+#65292+#26377+#21305+#37197+#26174+#31034+#12300+'{0} '+#22788+#21305+#37197+#12301+#65307+#38405+#35835+#19982+#23548+#22270+#24067+#23616+#19981+#20877+#26174+#31034+#26367+#25442+#34892+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#26597+#25214+#36755+#20837+#38450+#25238+#37325+#22797+#35746+#38405+#23548+#33268+#30340+#39640+#20142+#21047+#26032+#31454+#24577+#12290+#10+#10+#10+#10+'## V3.0.0.6'+#65288+'2026-12-19'+#65289+#10+#10+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#26080+#36793+#26694+#31383+#20307+#24674+#22797+#36793+#32536+#32553+#25918+#19982+#26631+#39064;

Result:=Result+#26639+#21452+#20987+#26368+#22823+#21270+'/'+#36824+#21407+#65288+#33258+#32472+#26631+#39064+#26639+#22768+#26126+#25302+#25341+#21306+#24182+#25913+#29992+#25193+#23637+#23458+#25143+#21306+#35013+#39280+#65289+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#22823+#32434+#25171+#24320+#26102+#25353+#20219+#24847+#38190+#37117+#20250+#25910+#36215+#30340+#26465+#20214+#20002+#22833+#38382+#39064+#65292+#29616+#22312+#20165+' Escape '+#25910+#36215+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#25972+#31383+#27700+#24179+#28378+#21160+#26465+#19982+#23548+#33322+#26639+#35774+#32622+#25353+#38062+#34987+#35009+#65306+#21491+#38190+#33756+#21333+#22352+#26631+#38067+#21046+#21040+#35270+#21475+#12289+'Git '+#24046+#24322+#33756+#21333+#38170+#23450+#22238+#38754+#26495+#12289+#26681+#33410+#28857+#28322+#20986+#20828+#24213+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#38142+#25509+#28857+#20987+#20307+#31995+#65306+#32593+#39029+'/'+#26412+#22320+#25991+#20214+'/'+#30446+#24405+'/'+#30456+#23545+#36335+#24452+#20840+#38754+#21487+#28857+#65292+#30456+#23545+#38142+#25509+#25353+#25991+#26723+#30446+#24405+#35299+#26512+#65307+'.md '+#24212+#29992;

Result:=Result+#20869+#25171+#24320+#65292+#30446+#24405+#19982+#25991+#20214+#21487+#20132+#36164+#28304+#31649+#29702+#22120+#25110+#22806+#37096+#32534+#36753+#22120+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#35774+#32622+#26032+#22686+#12300+#38142+#25509+#25171+#24320+#26041+#24335+#12301+#65288+#24212+#29992+#20869+#20248+#20808+'/'+#36164+#28304+#31649+#29702+#22120+'/'+#22806+#37096+#32534+#36753+#22120+#65289+#19982+#22806+#37096+#32534+#36753+#22120+#33258+#21160+#25195+#25551+#65288+'VS Code/Trae/Visual Studio/IntelliJ IDEA'+#65289+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#23548+#20986+#27700+#21360+#65306+'HTML/PNG/PDF '+#23548+#20986+#25353+#27700+#21360+#20559+#22909+#24179+#38138+#26059+#36716+#25991+#26412+#65288+'Word '+#26242+#19981+#25903+#25345+#65292+#21518+#32493+#29256+#26412+#36319+#36827+#65289+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#23548+#20837+' PDF '+#19982+' Word'+#65306+'PDF '+#36880+#39029+#25552+#21462+#12289+'docx '+#26631+#39064+#26679+#24335+#26144+#23556+#20026+' Markdown '+#26631+#39064+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#38405+#35835+#35270+#22270+#25490+#29256+#20027+#39064+#24212+#29992+#65306+'11 ';

Result:=Result+#22871+#20027+#39064+#30340+#26631+#39064+#37197+#33394+#19982+#35013+#39280+#12289+#24341+#29992+#35013+#39280+#26465+#36827+#20837+' Markdown '+#28210+#26579+#36335+#24452+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25991+#20214+#38754+#26495+#21015+#34920+'/'+#26641+#24418+#20999+#25442+#65288+#21015+#34920+#27169+#24335+#21547+' git '+#24509+#26631+#12289+#25302+#25341+#19982+#21491+#38190+#65289+#65292+#33258+#23450+#20041+#25490+#29256+#23383+#20307+#36873+#25321+#25345+#20037+#21270+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#24341+#23548+' live '+#38376+#31105+#19982+#32858+#20809+#20809+#26631+#65306+#27493+#39588+#20132+#20114+#23436+#25104+#21518+#35299+#38145+#12300+#32487+#32493+#12301+#65292+#20250+#35805+#24067+#23616+#24555+#29031+#24674+#22797+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-'+#26597+#25214+#21629+#20013+#22312+#38405+#35835+'/'+#39044+#35272+#35270+#22270+#20013+#33258+#21160+#28378+#21160+#23450+#20301+#12290+#10+#10+#10+#10+'## V3.0.0.5'+#65288+'2026-12-19'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#24341+#23548+#23548+#35272+#21319+#32423+#20026+#25925+#20107+#21345+#22235+#27169+#24335+#65288;

Result:=Result+'intro/live/result/final'+#65289+#65292+#27493+#39588+#28857+#12289+#19978+#19968+#27493+#12289+#22810+#20998+#29255+#32858+#20809+#36974+#32617+#19982+#25351+#31034+#29615+#19968+#24182+#21040+#20301+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26356+#26032+#33014+#22218+#28857+#20987+#24377+#20986+#38170+#23450+#26085+#24535+#23618+#65306+#25353+#26032+#22686+'/'+#20248+#21270+'/'+#20462+#22797+'/'+#31227+#38500+#20998+#32452+#30528+#33394+#65292+#21547+#23436+#25972+#26085+#24535+#19982+#31435+#21363+#26356+#26032+#20837+#21475+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#33756+#21333+#34917+#40784+#21407+#22411+#20840+#38598+#65306+#26032+#24314+#31383+#21475+#65288+'Ctrl+Shift+N'+#65289+#12289+#28436+#31034+#25991+#26723+#12289+#23548+#20837+#65288+'HTML '+#21487+#29992+#65289+#12289+#36873+#25321+#32534+#30721+#37325+#26032+#25171+#24320+#12289+#26174+#31034+#35789+#25968+#12289+#30028+#38754+#21160+#25928+#12289+#20840+#23631+#65288+'F11'+#65289+#12289+#25171+#24320+#25991+#20214+#20301+#32622+#12289+#20174+#24037+#20316+#21306+#31227+#38500+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#24555+#25463+#38190+#23545+#40784+#21407+#22411+#65306;

Result:=Result+'Ctrl+K '+#25554+#20837+#38142+#25509+#65288+#33258+#21160+#21253+#35065+#36873+#21306+#65289+#12289+'Ctrl+Z/Y'+#12289+#34892+#20869+#20195+#30721+'/'+#21024+#38500+#32447+'/'+#39640+#20142+'/'+#19978+#19979+#26631+#20116+#26465+#26684+#24335+#38190+#12289+'Alt+F/V/H '+#33756+#21333+#21152+#36895+#38190+#12289+#26012+#26464+#32858+#28966+#25991+#20214+#36807+#28388+#12289+'F11 '+#20840+#23631+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25991+#20214+#38754+#26495+#25490+#24207+#33756+#21333+#65288+#21333+#36873+#24102+#21246+#65289+#12289+#21491+#38190+#33756+#21333+' 32px '+#34892+#19982+' accent '+#24748+#20572+#12289+#25302+#25341+#24748+#20572+#34394+#32447+#39640+#20142+#12289+#21015+#34920+'/'+#26641+#25353+#38062+#20301+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#24037+#20855+#26465+#28322+#20986+#33756+#21333+#65306+#31364+#31383+#25353+' 5/8 '+#27133+#20301+#25910+#32435+#25353+#38062+#65292+#20004+#21015+#24377+#23618+#19982+#26041+#21521+#38190+#28459+#28216+#65307+'Mermaid '+#36873+#25321+#22120+#25913+#38170+#23450+#28014+#23618+#65292+#20998+#32452+#39029+#31614+#21152+' 110px '+#23454+#28210+#26579+#32553+#30053+#22270+#12290+#10+#10+'- ';

Result:=Result+#10024+'['+#26032+#22686+']-'+#29366+#24577+#26639+#25913+#28014+#21160+#33455+#29255+#19982+#21491+#19979+' toast'+#65288+'1900ms '+#33258+#21160+#28040+#22833+#65289+#65292+#20999+#25442+#31364+#31383+#26723+#33258+#21160+#25910+#36215+#25991+#20214+#23548+#33322+#24182+#25552+#31034+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#25991+#20214+#26641+#23618+#32423+#32553+#36827+#24674+#22797+#27599+#23618+' 16px'+#12289+#26681+#23376+#39033+#39030+#26684+#65292+#19982+#21407+#22411+#19968+#33268+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-UTF-8 BOM '+#25991+#20214+#19981+#20877+#25226+' front matter '+#28151+#20837+#22823+#32434+#65307+#39044+#35272+#30456+#23545+#36335+#24452+' svg/png '+#27491+#24120+#21152+#36733+#65288+'failed '+#21345+#26681+#22240+#28040+#38500+#65289+#65307+#20195+#30721+#22359+#24674+#22797+' Monarch '+#35821+#27861+#39640+#20142+#12290+#10+#10+'- '+#127912+'['+#20248+#21270+']-'+#40664+#35748+#37197+#33394+#25913+#20026+' teal'+#65307+#26631+#39064+#26639+' 34px '+#23545+#40784+#21407+#22411+#65288+'Git '+#33756+#21333+#20165+' Git '+#27169+#24335+#26174+#31034+#12289+#19979+#25289+#25353+#20869+#23481+#33258+#36866+#24212+#12289;

Result:=Result+#33756+#21333+#34892+' 32px/14px'+#65289+#65307+#24067+#23616+#36873+#25321+#22120+#25913+#22235+#21015+#32553+#30053+#22270+#65307+#21629+#20196+#38754+#26495+#26174+#31034+#20998+#32452+#19982+#25163+#21183+#65307+#35774+#32622+#24320+#20851+#25913+' 36'+#215+'20 '+#25320+#21160+#12289+#32534+#30721+'/'+#25442+#34892+#31526+#24402+#20301+#36890+#29992+#19982+#25991+#20214+#65307+#27169+#26495+#20013+#24515+#33014+#22218+#20998+#32452+#19982+#34892+#24748+#20572+#25805+#20316+#65307+#25490+#29256+#38754+#26495+#21345+#29255+#19982+' 430px '+#33258+#23450+#20041+#27169+#24577+#65307+#29366+#24577+#26639+'/'+#26029+#28857+'/'+#27700+#21360+#39044+#35272+#31561+#36880+#20687+#32032+#23545+#40784+#12290+#10+#10+#10+#10+'## V2.4.1.0'+#65288+'2026-12-13'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#22359+#25302+#25341+#25490+#24207+#25903+#25345+' Esc '+#38190+#21462+#28040+#65306+#25302+#25341+#20013+#25353+' Esc '+#31435+#21363+#32456+#27490+#24182+#28165+#29702+#25351+#31034+#32447+#65292+#25991+#26723+#39034+#24207+#19981+#21464+#12290+#65288+'V2.4.1.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#38405+#35835+#27169+#24335+#36873+#21306+#19977;

Result:=Result+#21512+#19968+#65306+#36328+#21015+#34920+#39033+#25302+#36873+#28431+#36873+#12289+#34920+#26684+#26694+#36873+#26080+#25928+#12289+#20195+#30721+#22359+#34892+#21629+#20013+#38169+#27573+#65292+#22797+#21046+#25340+#25509+#19968+#24182+#20462+#27491+#12290+#65288+'V2.4.1.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#30495+#26426+#34920+#26684+#20173+#26080+#27861+#36873+#25321+#30340+#19977+#26681+#65306+#34394+#25311+#21270+#35013+#39280+#22120+#33268+#34920+#26684+#35782+#21035+#33853+#31354+#12289+#20998+#24103+#32493+#24314+#28431+#27880+#20876+#36873+#21306+#12289+#24816+#24615+#22359+#37325+#24314+#33268+#27880+#20876+#34920+#22833+#32852+#12290+#65288+'V2.4.1.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#38405+#35835+#35270+#22270+#39318+#25353+#27491+#25991+#35270+#21475+#25972+#20307+#24179+#31227+#65306+#20851+#38381+#39044+#35272+#28378+#21160+#22120+#30340+#28966+#28857+' BringIntoView'+#65292+#25302+#21160+#33853+#28857+#24674+#22797+#20934+#30830+#12290+#65288+'V2.4.1.0'+#65289+#10+#10+'- '+#128295+'['+#24037+#31243+']-'+#36824+#21407+#34987+#27880+#37322+#28165+#29702+#35823+#20260+#30340+#23433+#35013+#33050+#26412+#65292+#21516;

Result:=Result+#27493+#24555+#29031+#26657+#39564+#20540+#65292+#23433+#35013+#22120+#22865+#32422+#27979+#35797+#24674+#22797+#36890+#36807+#12290+#65288+'V2.4.1.0'+#65289+#10+#10+'- '+#128295+'['+#24037+#31243+']-'+#24211+#32423+#27979+#35797+#24037+#31243+#24674+#22797+#21487+#32534+#35793+#65292+#20004+#20363+#36807+#32039+#26029+#35328+#25353+#23454+#38469+#21475+#24452+#26657+#20934+#12290+#65288+'V2.4.1.0'+#65289+#10+#10+'- '+#128295+'['+#24037+#31243+']-'+#27880+#37322+#28165+#29702+#22120+#35206+#30422+#38754+#24378+#21270+#65306+#26032+#22686+' Shell/T4 '+#28165+#29702+#65292+#20860+#23481+' CSS'+#12289+'Astro '+#19982+#20869+#23884+#33050+#26412+#65292+#19981+#20877+#35823+#20260+' Inno '+#24120+#37327+#12290+#65288+'V2.4.1.0'+#65289+#10+#10+'- '+#128295+'['+#24037+#31243+']-'+#38405+#35835+#21491+#38190+#26657+#39564+#20860+#23481+#26032+#26087+#27491+#25991+#25511+#20214+#65292+#20195+#30721+#22359+#22797+#21046+#33756+#21333+#25353+#35774+#35745+#25918+#34892+#12290+#65288+'V2.4.1.0'+#65289+#10+#10+#10+#10+'## V2.4.0.0'+#65288+'2026-12-11'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-Mermaid '+#22270+#34920+#23478+#26063+#25193+#33267+' 33 '+#31867+#65288;

Result:=Result+#23545+#40784+' Mermaid 12.1.0 '+#23448+#26041+#20840+#38598+#65289+#65306+#26032+#22686+#32431+' .NET '+#33258+#24314+#28210+#26579+#23618+#65292+#34917+#40784+#27891+#36947+#12289+#29992+#20363+#12289+'ZenUML '+#26102+#24207+#12289+'Agent '+#27969+#31243+#12289+#40060+#39592+#12289+'Wardley '+#22320+#22270+#12289+'Cynefin '+#26694+#26550+#12289+#20107+#20214+#24314+#27169+#12289+#32593+#26684+#24067+#23616+#20061+#31867+#65288+'Mermaider '+#24211+#26410+#35206+#30422+#19988+#19978+#28216+#26080+#25490+#26399+#65289+#65307+#33258+#24314+#23478+#26063+#19982+#24211+#31471+#22270+#22411+#20849+#29992+#21516+#19968+#31649+#32447+#8212+#8212+#26126+#26263+#20027+#39064+#36319+#38543+#12289+'LRU '+#32531+#23384+#12289+#25918+#22823+#26597+#30475+#12289+#20844+#20247+#21495+#22797+#21046+#36716+#22270+#20840+#37096+#33258+#21160+#29983+#25928+#65307+#22270+#37492+#26032+#22686+#12300+#32467+#26500+#19982+#27969+#31243+#25193+#23637+#12301+#20998+#32452+#65292+#25554+#20837+#29255+#27573+#19982+#21629+#20196+#38754+#26495+#21516+#27493+#25193+#23481+#65292+#22235+#35821+#35328+#25991+#26696+#40784+#22791+#12290+#65288+'V2.4.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462;

Result:=Result+#22797+']-'+#33258+#24314+#23478+#26063+#35270+#35273+#33258+#26816+#36718+#19971+#39033+#65306+#40060+#39592+#22270+#23618+#32423+#25442+#31639+#38169+#35823+#33268+#20840+#37096+#31867+#21035+#24182+#36827+#31532+#19968+#26681+#21050+#65307+'ZenUML '+#29420+#31435+#34892+' @return '+#22238+#25191+#35823+#30011+#23454+#32447+#12289+#23884+#22871+#26041+#27861+#35843+#29992+#32570+#35843+#29992+#31661+#22836+#65307+'Agent '+#27969+#31243+#34394+#32447+#19982+#21152+#31895+#36793+#25972+#31867+#20002+#22833+#65288+#36793+#38376+#27099+#19981+#35748+' -.->/==> '+#35760+#21495+#65289+#12289+#33410+#28857+#21040+#23481+#22120+#24341+#29992+#36793+#34987+#36807+#28388+#35823+#20002+#12289+#23481+#22120+#36974+#30422+#25104+#21592+#36793+#65307+#29992+#20363+#22270+' actor '+#26631+#31614+#24102+#35821+#27861+#24341+#21495+#12289+'include/extend '+#20462+#39280+#36793+#24178+#25200+#20998+#23618+#33268+#29992+#20363+#25955+#33853+#36793+#30028+#22806+#65307+#20107+#20214+#24314+#27169+#30011+#24067+#24213+#37096+#22823+#29255+#30041+#30333+#65307+'Cynefin '+#36801+#31227+#36793+#30422+#20303+#22495+#20869+#26465+#30446+#65307+'Wardley '+#26631+#27880+#19982+#32452+#20214;

Result:=Result+#26631+#31614+#37325+#21472+#12290+#65288+'V2.4.0.0'+#65289+#10+#10+'- '+#128230+'['+#20381+#36182+']-Avalonia '+#20840+#23478+#26742+' 12.2.1'+#65307+'Semi.Avalonia 12.2.0-beta2'+#65288+#23545+#40784+' Avalonia 12.2 '+#32447+#65289+#65307+'TextMateSharp 3.0.1 '+#36716+#27491+#24335+#65307+'ModelContextProtocol '+#19977+#21253+' 2.4.1'+#65307+'Svg.Skia 5.2.5 '+#19982+' Svg.Controls.Skia.Avalonia 12.2.0.1'+#65307+'Ursa.Themes.Semi 2.3.2'+#65307+'ReverseMarkdown 6.4.1'+#12289+'PdfPig 12 '+#26376+' alpha'+#12289+#27979+#35797+#26632+#19977+#20214+#38543+#21319+#65307+'ImageSharp '+#23432+' 3.1 '+#23614+#29256+#65288+'3.2 '+#36215+#26500+#24314+#26399+' license '+#26657+#39564+#25318+#25130+#65289+#65307+'SkiaSharp/HarfBuzzSharp '+#32500+#25345+' Win7 '+#20860+#23481+#20923+#32467+#32447+#19981+#21160+#12290+#65288+'V2.4.0.0'+#65289+#10+#10+#10+#10+'## V2.2.2.5'+#65288+'2026-12-08'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26368+#36817+#25171+#24320+#33756+#21333+#26032+#22686+#12300+#26368+#36817+#25991+#20214+#22841+#12301+#20998+#21306+#65306+#25171+#24320+#25991+#20214+#22841+#65288+#24037+#20316+#21306+#65289+#33258+#21160+#35760+#24405+#65292;

Result:=Result+#26368+#22810+' 5 '+#26465+#12289+#21435+#37325+#32622+#39030+#65292+#28857+#20987+#25972+#30446+#24405+#36827+#24037+#20316+#21306+#65307+#30446+#24405+#24050+#28040+#22833+#33258+#21160+#31227+#20986+#24182+#25552+#31034+#65288+#22235+#35821+#35328+#65289+#65307+#12300+#28165+#31354+#26368+#36817+#35760+#24405+#12301+#25991+#20214+#19982+#25991+#20214+#22841+#19968+#36215+#28165+#12290+#65288+'V2.2.2.5'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#39044+#35272+#37324+#28857+#20987+#38142+#25509+#19968+#27425+#24377+#20986+#20004+#20010+#27983+#35272+#22120+' Tab'+#65306+#25171+#24320+#36923+#36753+#22312+#27573+#25511+#20214+#33258+#36523+#19982+#25346+#25509+#23618+#21508+#23384+#19968+#20221+#12289+#21516+#19968+#27573+#33853+#20004+#26465+#36335+#24452+#21472+#21152+#25191+#34892+#65307+#25910+#25947+#20026+#25171+#24320+#21807+#19968+#24402+#23646+#27573+#25511+#20214+#65292+#25346+#25509+#23618+#21482+#19978+#25253+#23487+#20027+#65288+#38450+#38035+#40060+#30830+#35748+#35821+#20041+#19981+#21464+#65289+#65307+#26032+#22686+#30495+#40736+#26631+#22238+#24402+#38025+#12290+#65288+'V2.2.2.5'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#22806;

Result:=Result+#37096+#25913+#20889+#25991+#26723+#24341+#29992+#30340+#22270+#29255+#21518+#39044+#35272+#19981+#26356+#26032+#65288+#20999+#36208+#20877+#20999+#22238+#25165+#21047+#26032+#65289+#65306+#22270+#29255+#25353+#24341+#29992+#31934+#30830+#37325+#36733+#8212+#8212+#22806+#37096+#25991+#20214+#21464+#21270+#25353+#36335+#24452+#21305+#37197+#22312+#26641+#22270+#29255+#65292+#37325+#31639+#32531+#23384+#38190+#65288+#21547+#25991+#20214+#22823+#23567+'+'+#20889+#20837+#26102+#38388+#65289+#37325+#26032+#35299+#30721+#65307+#24037+#20316+#21306+#20107+#20214+#27969+#65288+'JIT '+#20107+#20214+' / AOT 10 '+#31186+#25351+#32441+#36718+#35810+#65289+#19982+#21333+#25991+#20214+#30417+#35270+#21452+#36335+#35302+#21457+#65292+#26410+#24341+#29992+#23454+#20363+#38646+#25104+#26412+#12290+#65288+'V2.2.2.5'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#25991+#20214+#30417+#35270+#31283+#20581+#24615+#19977+#20214+#65306+'AOT '+#19979+#21333+#25991+#20214+#30417+#35270+#31105+#29992+' FileSystemWatcher '+#20107+#20214+#30417+#25511+#65288+#27492+#21069+#27839+#29992+#65292+#26412+#24212+#29992+#26366+#26377+#38543+#26426+#26080+#26632+#23849+#28291+#21490+#19988+' AOT ';

Result:=Result+#26080+#26632+#21487+#26597+#65289+#65292+#25913+' 10 '+#31186+#21608+#26399+#25139+#26816+#26597+#65288+#19982+#25991+#20214+#26641+#25351+#32441+#36718+#35810+#21516+#39057+#65292+#31283+#24577+#38646+#24320+#38144+#65289+#65307+'JIT '+#19978+#21516+#27454+#36718+#35810+#20828+#24213+' FSW '+#38745+#40664+#27515+#20129+#65288+#28322+#20986+#21518+#20572+#27490+#25243+#20107+#20214+#65292+#23448+#26041+#30830+#35748+' bug dotnet/runtime#81226'+#65289+#65307+#20840+#37096+' FSW '+#20107+#20214+#22788+#29702+#22120+#34917+#23432+#21355+#65288+#22238+#35843+#25243+#26410+#25429+#33719+#24322+#24120+#20250+#32456+#27490+#36827+#31243+#65292+'#41737 '+#35774+#35745+#34892+#20026+#65289+#65292+'Error '+#33258+#21160+#37325+#21551+#38142+#20445+#30041+#12290+#65288+'V2.2.2.5'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-scroll-drag '+#38376+#31105+#22330+#26223+' CI '+#31283+#23450+#24615+#19977+#20462+#65306+#25506+#38024+#20808+#24320+#25991+#26723+#20877+#20999+#38405+#35835+#24067+#23616+#65288+#24178+#20928+#37197+#32622+#26032+#29992+#25143+#40664+#35748+#21363+#26102+#32534+#36753+#12289+#39044+#35272+#38754+#26495+#19981+#23384+#22312+#23548+#33268+' CI '+#24517;

Result:=Result+#31354+#24341+#29992+#65289+#12289+#21629+#21517+#25511+#20214+#32570+#22833+#33258+#35777+#12289+#22833+#36133+#26102+#25226+#25506+#38024+#36755+#20986+#36880+#34892+#20889+#36827+#38169+#35823+#27880+#35299+#19982+#27493+#39588+#25688+#35201+#12290+#65288+'V2.2.2.5'+#65289+#10+#10+#10+#10+'## V2.2.2.4'+#65288+'2026-12-06'+#65289+#10+#10+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#22359+#25302+#25341+#25490+#24207+#12300+#20986+#29983+#21363+#27515+#12301+#22235+#36830+#65306+#25226+#25163+#34987+#26174+#31034+#38754+#20999+#25442+#23396+#20799+#21270+#65288+'SetDisplay '+#30340+' Clear '+#19981+#34917+#22238+#24120+#39547+#20214+#8212+#8212+#24748+#20572+#26102+' IsVisible '+#32622+#30495+#12289+#25511+#20214+#28216+#31163+#26641+#22806+#65292+#30028+#38754+#27704+#19981+#20986+#29616+#65289+#65307+'ButtonBase '+#31867+#22788+#29702+#22120+#25226+' PointerPressed '+#26631+#25104+#24050+#22788+#29702+#65288+#40664+#35748+#35746+#38405+#27704+#36828+#36718+#19981+#21040+#65292+#25302+#25341+#24490+#29615+#20174+#26410+#21551+#21160+#65289+#65307+#25226+#25163+#25552+#31034+#26412+#22320+#21270+#27515+#38190+#65288+#22235+#35821+' JSON '+#40784+#20840+#32780+#29983;

Result:=Result+#25104+#23383+#27573+#32570+#22833+#65292+#20195+#30721+#30828+#32534+#30721+#20013+#25991+#65289+#65307+#25554+#20837+#25351+#31034+#32447+#20174+#26410+#32472+#21046+#65288+'AdornerLayer '+#21482+#25490+#24067+#24102+' AdornedElement '+#30340+#23376+#39033+#65292+#34917+#19978+#22768+#26126+#21518+#20559+#31227+#26356+#26032+#21448+#19982+#25490+#24067+#23545+#19981+#19978+#36134+#8212+#8212+#25913+#20026+#23481+#22120+#33258+#25345+#35206+#30422+#23618+' Canvas'+#65289+#12290+#26032+#22686+' record-reorder '+#25506+#38024+#65306+#30495+#40736+#26631+#20840+#31243+#20845+#29366+#24577+#65292+#38025+#12300+#25226+#25163+#21487+#35265+#25346+#26641+' / '+#25353+#19979+#20986+#25351+#31034+#32447+' / '+#26494+#25163+#25764+#32447+' / '+#33853+#20301+#25913+#24207+' / '+#25764+#38144+#36880+#23383+#33410+#36824+#21407+#12301+#20116+#26465+#19981+#21464+#37327+#65292+#25509+#20837+#21457+#24067+#26657+#39564+#19982+' CI'+#65288+'UiVerification '+#21313+#22235+#22330+#26223+#65289+#12290+#65288+'V2.2.2.4'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#21363+#26102+#32534+#36753+#21024+#38500+#22270+#29255+#21518+#22823+#30333+#21344+#20301+#65306+#21547+#22270;

Result:=Result+#27573+#33853+#23646+#24120+#39547+#32534+#36753+#65292+#22270+#29255+#35821+#27861+#34987+#21024+#25481+#21518+' HasImageSyntax '+#36716+' false '+#20351+#34892+#20869+#22270+#29255+#23487+#20027+#30340+#23432+#21355+#30701+#36335+#8212+#8212+#27492+#21069+#21482+#27880+#20837+#12289+#20174+#19981+#25764+#19979+#65292+'828'+#215+'518 '+#30340+' Image '+#20804+#24351+#24748+#22312+#21487+#35265+#32534+#36753+#23618+#19978+#19981+#22238+#25910+#12290+#27880+#20837+#25913+#21452+#21521+#65288+#20197+#32534+#36753+#26694+#23454+#26102+#25991+#26412+#21028+#23450+#35821+#27861+#65292+#28040+#22833+#21363+#28165+' presenter.ImageUrl '+#24182+#25764+#20301+#22270+#23618+#65289+#65292+#23432+#21355+#25918+#23485+#21040+#12300+#32534+#36753+#20013+#12301+#65307+#26032+#22686+' InlineImageDeleteReclaimTests '+#22238+#24402+#38025+#12290+#65288+'V2.2.2.4'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20844+#20247+#21495+#22797+#21046+#26679+#24335+#23545+#40784+#32534+#36753+#22120+#27801+#30418+#65306+#24341+#29992+#22359+#19981+#20877+#34987+#20844+#20247+#21495+#26367+#25442+#25104+#33258+#24102+#38738+#32511+#24341+#29992+#32452+#20214+#65288+#25913+#30001;

Result:=Result+' section '+#25658+#24102+#24038+#36793+#26694+#19982+#20027+#39064+#24213+#33394+#65289+#65307+#20840+#37096+#24213+#33394+#25913+' background-color '+#38271+#20889+#65288+#20844+#20247+#21495+#21093+' background '+#31616+#20889+#65292+#27492+#21069+#34920+#22836+#24213+#33394+#20002+#22833+#12289+#20195+#30721+#22359+#33853+#21040+#32534+#36753+#22120+#40664+#35748+#24213+#33394+#65289+#65307+#20108+#32423+#26631+#39064+#24213+#32447+#36319+#38543+#20027+#39064+#36880+#32423+#26631+#39064+#33394+#65288+#27492+#21069+#22266+#23450+#28784+#33394+#36793+#26694+#33394+#65289+#65307+#34920+#26684+#23545+#40784+#38405+#35835+#35270+#22270+#65288+#34920+#22836+#24213+#33394+#21152+#31895+#12289+#27491+#25991+#34892+#21482+#30041+#27178+#21521+#34892+#32447+#65292+#19981+#20877+#20840+#32593+#26684+#31446+#32447+#65289+#65307+#21322+#36879+#26126+#20027+#39064+#33394+#25353+#30333+#24213+#21512+#25104+#19981+#36879+#26126+' 6 '+#20301+#33394+#65288+#20844+#20247+#21495+#19981+#35299+#26512+' 8 '+#20301+' #AARRGGBB'+#65289+#12290+#65288+'V2.2.2.4'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#38405+#35835+#20272+#39640+#19977+#20462+#65306+#33050+#27880+#32452+#25353;

Result:=Result+#12300+#26465+#25968+#215+#34892+#25968+#12301+#20272+#39640+#65288+#27492+#21069+' Markdig '+#30340+#33050+#27880+#32452+' SourceSpan '+#35206+#30422+#25972+#31687+#65292+#25353+#28304+#30721+#38271+#24230+#20272+#20986+' 13 '+#19975+#20687+#32032+#65292+#29420+#21344+#39318+#24103+#28378+#21160+#26465+#24635+#39640+#19977+#25104+#22810+#65289+#65307+#36328+#20999+#25442+#39640+#24230+#32531+#23384+#21482+#25910+#30495+#23454+#37327+#27979+#24182+#25353+#12300+#22359+#25351+#32441+'+'+#26679+#24335+#31614+#21517+'+'+#37327+#27979+#23485+#24230+#26742+#12301+#20998+#26742+#65288+#27492+#21069+#20272+#20540+#19982+#38646+#23485+#24230+#39318+#24103+#30340+#37327+#27979+#34987+#24403+#25104+#23454+#27979+#22238+#20889+#65292+#25442+#25490+#29256+#20027+#39064+#21518+#26087+#39640+#24230+#20018+#36827+#26032+#25490+#29256+#65289+#65307+#34892+#20869+#25991+#26412+#23485+#24230+#19981+#20877+#29992+' Inline.ToString()'+#65288+#36820+#22238+#30340+#26159+#31867+#22411+#20840+#21517+#65292+#33050+#27880+#22238+#38142+#34987+#37327+#25104+#19968+#20018+#31867+#22411+#21517+#65289+#12290+#65288+'V2.2.2.4'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#25353+#31867+#22411;

Result:=Result+#20272+#39640+#23545+#36880+#22359+#23454+#27979+#30011+#20687+#26657+#20934+#65306+#27491+#25991+#25353+#28210+#26579+#25991+#26412+#23485+#24230+#25240+#34892+#65288+#20840+#35282+' 1em/ASCII 0.5em/'+#31354+#30333+' 0.25em'+#65289+#12289+#34920+#26684+#25353+#34892+#25968+#21152+#21333+#20803+#26684+#23383+#31526+#37327+#12289+#26631+#39064+#25353+#23383+#21495+#32463+#39564+#31995+#25968+#65307+#20854+#20313+#31867+#22411+#21512+#35745+#20559+#24046+' '+#8722+'36%'+#8594+#8722+'3.3%'+#65292+#24040+#25991+#26723+#39318+#24103+#28378+#21160+#26465+#24635+#39640+#19982+#30495+#23454+#20540+#24046+' 0.16%'+#65288+#27492+#21069+' 15%'+#65289+#65292+#24555+#25302+#20840+#31243+#24635+#39640+#27874+#21160+' 33%'+#8594+#19981+#36275+' 1%'+#12290+#65288+'V2.2.2.4'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21457+#24067+#38376+#31105+#26032+#22686+#20004+#20010+#22330+#26223+#65306+'scroll-drag'+#65288+#28378+#21160+#26465+#24555+#25302+#19981+#21345+#27515+#8212+#8212+#24040+#25991+#26723+#25353+#20303+#28369+#22359+' 20 '+#22823+#27493+#24448+#36820+#65292+#38025+#25302+#21160+#20840+#31243+#29289+#21270+#38598+#21512+#20445+#25345+#31383+#21475+#21270+#12289;

Result:=Result+#21333+#27493+#19981+#30772+' 5 '+#31186+#22825+#33457+#26495+#12289+#25302+#23436+#35270+#21475+#20840+#35206+#30422+#65292+#36880+#22359+#20272+#39640+#30011+#20687+#33853+' artifacts'+#65289+#65307+'record-reorder'+#65288+#22359+#25302+#25341+#25226+#25163+#30495+#40736+#26631+#20840+#31243+#20116+#26465+#19981+#21464+#37327+#65289+#12290+#20004+#22330+#26223+#38543+#21457+#24067+#26657+#39564+#33050+#26412+#19982+' CI '+#36816+#34892+#65292+'UiVerification '+#21319+#33267+#21313+#22235+#22330+#26223+#12290+#65288+'V2.2.2.4'+#65289+#10+#10+#10+#10+'## V2.2.2.3'+#65288+'2026-12-01'+#65289+#10+#10+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#22260+#26639+#34917+#20840+#35821+#35328+#27745+#26579+#65306+#25970+' ```csharp '+#22238+#36710+#65292+#21491+#19979+#35282+#35821+#35328+#26694+#21482+#26174+#31034+#35821+#35328+#21517+#65288+#27492+#21069+#26680+#24515+#25226+#25972+#34892+#37325+#22797+#25340+#25509+#65292+#35821+#35328+#25552+#21462+#25104+' csharp```csharp`` '+#65289+#65307+#21547+#21453+#24341+#21495+#30340+#35821+#35328+#25353+' CommonMark '+#21028+#38750+#27861+#22260+#26639+#30452+#25509+#19981+#36716+#25442+#65307+#21453+#24341+#21495+#36864+#20986;

Result:=Result+#33258+#21160+#37197+#23545+#65288+'``` '+#38190+#20837+#27969+#20248+#20808+#65292+#19981+#20877+#34917+#20986+#31532+#22235+#26522+' `'+#65289+#65307+#26087+#27573+#33853+#22833+#28966+#25552+#20132+#19981+#20877+#25226+#21407+#25991+#20889+#22238+#20195+#30721+#22359+#27491+#25991+#12290+#65288+'V2.2.2.3'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#21363+#26102+#32534+#36753+#23383+#20307+#38169+#20301+#65306+#32431+#25991+#26412+#27573+#33853+#32534+#36753+#24577+#19982+#28210+#26579+#24577+#30340+#23383+#20307+#26063+'/'+#23383+#21495+'/'+#34892+#39640+#23436+#20840+#19968+#33268+#65288+#27492+#21069+#33258+#32472+#27573+#25511+#20214+#36335+#24452+#36827+#32534+#36753+#24517+#33853+#20828+#24213+#20998+#25903+#65292+#36827+#20986+#32534+#36753+#25991+#23383+#26126+#26174+#36339+#21160+#65289+#12290+#65288+'V2.2.2.3'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#22359+#39318+#24453+#21150+#26631+#35760+#65306+#34892+#39318+' [] / [ ] / [x] '+#21152+#31354+#26684+#24403+#22330+#36716+#22797+#36873+#26694+#21015+#34920+#39033+#65292+#21246+#36873+#24577+#38543+#26631+#35760+#65292+#22238+#36710+#33258+#21160+#32493+#39033+#12290+#65288+'V2.2.2.3';

Result:=Result+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#20195+#30721+#22359+#35821+#35328+#26694+#25913+#21482+#35835+#26174+#31034+#35821+#35328+#21517+#65288+'Typora '+#24335+#24102+#24213+#33394+#24748+#28014+#65289+#65292+#28857+#20987+#25165+#36827+#20837+#32534+#36753+#65292+#35823+#31896+#36148+#19981+#20877+#27745+#26579+#35821+#35328+#12290+#65288+'V2.2.2.3'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20999+#25442+#25991+#26723+#24378+#21046+#36864+#20986+#32534+#36753+#20013+#30340+#22359+#65292+#26410+#25552+#20132+#30340+#32534+#36753+#20869+#23481+#19981+#20877+#24182+#20837+#26032+#25991+#26723+#12290+#65288+'V2.2.2.3'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#24320+#21551+#33258+#21160+#20445+#23384+#21518+#20999+#25442+#25991+#20214+#38745+#40664+#20445+#23384+#65292+#19981+#20877+#24377+#30830+#35748+#26694+#25171+#26029+#33410+#22863+#12290+#65288+'V2.2.2.3'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#25991+#20214+#21015+#34920+#25913+#36164+#28304+#31649+#29702+#22120+#24335+#33258+#28982+#25490+#24207+#65306+'10- '+#27491+#30830+#25490+#22312+' 1- '+#19982+' 2- '+#20043+#21518+#65292+#25968+#23383+#27573+#25353+#20540+#27604;

Result:=Result+#36739+#12290+#65288+'V2.2.2.3'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-Git '+#24509+#31456+#21521+#19978+#21457+#29616+#20179+#24211+#26681+#65306+#23376+#30446+#24405+#25171+#24320+#30340+#24037+#20316+#21306+#21363+#26102+#26174+#31034+#24509+#31456+#65292+#19981+#20877+#38656+#35201+#25163+#21160+#28857+#19968+#19979+' Git '+#33756+#21333+#12290+#65288+'V2.2.2.3'+#65289+#10+#10+#10+#10+'## V2.2.2.2'+#65288+'2026-11-30'+#65289+#10+#10+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#38271+#20195+#30721+#39318+#36733+#19977+#20462+#65306+#36229+#22823+#20195+#30721+#22359+#19981+#20877+#21452+#20493+#20998+#35789+#65288+#27492+#21069+#21516+#27493+#20840+#37327+#20998+#35789+#21518+#20002+#24323+#12289+#21518+#21488+#20877+#20998+#19968+#27425+#19988+#31532+#19968+#36941+#25171+#22312+' UI '+#32447+#31243+#65289+#65307+#34892+#23569+#23383+#31526+#22810+#30340+#21387+#32553+#20195+#30721+#19981+#20877+#39640+#20142+#20026+#31354+#65307+#39640+#20142+#25442+#35013+#20445+#25345+#36873+#21306+#19982+#25442+#34892+#29366+#24577+#12290+#65288+'V2.2.2.2'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#27491+#25991+#22270+#29255+#20998+#26742+#35299+#30721+#65306;

Result:=Result+#25353+#26174+#31034+#23485+#24230+#38477+#37319+#26679+#65288+#21482+#38477+#19981+#21319+#65289+#65292+'4000px '+#25130+#22270+#31283+#24577+#20869+#23384+#32422+' 48MB'+#8594+'3MB'+#65307+#21152+#36733+#22833+#36133+' 30 '+#31186+#36127+#32531+#23384+#65292+#28378+#21160+#37325+#29289+#21270+#19981+#20877+#37325+#22797+#21457+#36215+#22833+#36133+#35831+#27714+#65307+#21551+#29992+#36828+#31243+#22270+#29255+#30913+#30424+#32531+#23384+#65288+#27492+#21069+#26410+#37197+#32622+#30446+#24405+#65292+#36828+#31243+#22270+#27599+#27425+#37325+#26032+#19979+#36733+#65289+#65292+#20108+#27425+#25171+#24320+#31186+#20986+#12289+#26029+#32593+#21487+#30475+#12290+#65288+'V2.2.2.2'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#38405+#35835+#22686+#37327+#28210+#26579+#24341+#29992+#21453+#21521+#32034+#24341+#65306+#26631+#39064+#22686+#21024+#21363+#26102+#21047+#26032+' [TOC]'+#65288+#27492+#21069+' TOC '+#38472+#26087+#26631+#39064+#19981+#26356+#26032+#65289+#65307+#24102+#33050+#27880+'/'+#38142+#25509+#24341+#29992+#30340+#38271+#25991+#26723+#23616+#37096+#32534+#36753+#19981+#20877+#25972+#31687+#20840+#37327+#37325+#28210+#26579+#65288+#33050+#27880+#25991;

Result:=Result+#26723+#27492+#21069+#27704+#36828+#20840+#37327+#65289+#12290+#65288+'V2.2.2.2'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#21363+#26102+#32534+#36753+' slash '+#33756+#21333+#65306+#27573+#33853+#31354+#34892+#36755+#20837+' / '+#24377+#20986+#22359+#31867+#22411+#33756+#21333+#65288+#26631+#39064+'/'+#21015+#34920+'/'+#24453+#21150+'/'+#20195+#30721+#22359+'/'+#24341+#29992+'/'+#34920+#26684+'/'+#20998+#38548+#32447+'/'+#22270+#29255+#65289+#65292+#32487+#32493+#25171+#23383+#23454+#26102+#36807+#28388+#12289+#26041+#21521+#38190+'+Enter '+#30830+#35748+#12289+'Esc '+#20851+#38381+#12290+#65288+'V2.2.2.2'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#21363+#26102+#32534+#36753+#22270+#29255+#25991+#20214+#25302+#25918+#65306+#20174+#36164+#28304+#31649+#29702+#22120+#25302+#22270+#36827+#32534+#36753+#22120+#65292+#25353+#33853+#28857+#20301+#32622+#25554+#20837+#24182+#33258+#21160+#22797+#21046+#36827+' assets/'+#12290+#65288+'V2.2.2.2'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#31896+#36148+#32593+#39029+#20869+#23481+#36716+' Markdown '+#21319+#32423+#65306+#31896+#36148+#32423+#32852+#65288+#22270+#29255+#8594+'HTML'+#8594+#25991+#26412;

Result:=Result+#26234+#33021+#20998+#27969+#65289+#65307+#36716+#25442+#25439+#22833+#20197+#20998+#31867+#26126+#32454+#25552+#31034+#65288+#22914+#12300+#26679+#24335+#19982+#33050+#26412+#215+'2'+#12289+#22270+#29255+#215+'1'+#12301+#65289+#65307+#32570+' src '+#22270+#29255+#32435+#20837+#25439+#22833+#28165+#21333+#12290+#65288+'V2.2.2.2'+#65289+#10+#10+'- '+#128230+'['+#20381+#36182+']-PdfPig '+#36319+#26032+' alpha'+#12289+'ReverseMarkdown 6.3.1'+#65307+#20013+#22830+#21253+#28165+#21333+#31227+#38500+' 3 '+#20010+#38646+#24341+#29992+#27515+#26465+#30446+#65288+'DI '+#30001+#26694+#26550+#33258+#24102+#12289+'Xaml.Loader '+#19982+' System.Drawing.Common '+#26080+#28040+#36153+#65289+#12290+#65288+'V2.2.2.2'+#65289+#10+#10+#10+#10+'## V2.2.2.0'+#65288+'2026-11-25'+#65289+#10+#10+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#38405+#35835+#35270+#22270+#40664+#35748+#20840+#37327+#24067+#23616+#65306+#26222+#36890+#25991+#26723+#19981+#20877+#36208+#31383+#21475+#34394+#25311+#21270+#65292+#25972+#31687+#37327+#27979+#25490+#21015+#65292+#31383+#21475+#21028+#23450+#28418+#31227+#36896+#25104+#30340+#12300+#28378+#21160+#20986+#29616+#31354+#30333+#24102+#12301+#38543+#26550;

Result:=Result+#26500+#36864+#22330+#65307+#36229+#38271+#27969+#24335+#25991+#26723+#20173+#21487+#26174+#24335+#24320+#21551+#34394+#25311+#21270+#65292+#24310+#36831+#24314+#22359+#38408+#20540+#25913+#20026+#21487+#37197+#32622+#65288+#21407+#30828+#32534+#30721+' 200 '+#22359+#65289+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#12300+#25302+#21160+#38405+#35835+#21518+#28857+#20987+#27491+#25991+#65292+#35270+#21475+#19978+#31227+#12301+#19977+#20462+#65306+#28857+#20987+#27491+#25991+#20004+#20391+#30041+#30333+'/'+#22359+#38388+#31354+#38553+#19981+#20877+#25226+#20809+#26631+#19982+#35270+#21475+#25341+#21040+#25991+#26723+#26411+#27573+#65288+#12300+#28857+#27491+#25991+#26411+#23614+#20043+#19979+#33853+#26411+#27573+#12301+#30340+' Typora '+#35821+#20041+#20445+#30041+#65289+#65307+#25581+#31034+#22359+#19981+#20877+#20026+#38706+#20986+#24213+#36793+#25110+#23545+#40784+#22359+#39030+#25972+#20307+#28378+#21160+#65292+#22359+#39030+#21487+#35265+#26102+#35270+#21475+#20445+#25345+#19981+#21160+#65307+#39044+#35272+#36319+#38543+#32534+#36753+#22120+#20809+#26631+#25913+#12300+#36319+#38543+#19981+#25250+#23631+#12301+#8212+#8212+#30446;

Result:=Result+#26631+#34892+#22312+#35270+#21475+#20869+#19981+#25386+#21160+#65292+#38405+#35835+#20013+#28857+#20219+#21153+#26694+#31561+#27491+#25991+#21464+#21270+#19981+#20877+#25226+#35270+#21475+#25341+#21521+#32534+#36753+#22120+#20809+#26631+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#21363+#26102+#32534+#36753+#25764+#38144+#26632+#32479+#19968+#24182+#31934+#30830+#24674+#22797+#36873+#21306+#65307+'Esc '+#21407+#23376+#21462+#28040+#32534+#36753+#19981+#20877+#25226+#21322+#25104+#21697+#20889+#22238+#27491+#25991+#65292+'Raw '+#22359+#21516+#27493+#20462+#27491+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#28165+#38500+#26684+#24335+#25913+#25353+' Markdown '+#35821+#20041+#35299+#26512+#65292+#19981+#20877+#35823+#20260+#34892+#20869+#35821+#27861+#32467+#26500+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20195+#30721+#22359+#22238+#20889+#20445+#30041+#22260+#26639+#26631+#35760+#19982+#23884+#22871+#19978+#19979+#25991+#65292+#32534+#36753+#20195+#30721+#19981+#20877+#20002+#22833+' ``` '+#35821+#35328+#26631+#27880+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#128027;

Result:=Result+'['+#20462+#22797+']-'+#34920+#26684+#21333+#20803+#26684+#20869+#25442+#34892+#36716+' HTML '+#25442+#34892+#19981+#20877+#30772+#22351+#34920+#26684+#32467+#26500+#65292+#34917+#40784+#21333+#20803+#26684+#38388+' Tab / Shift+Tab '+#32593+#26684+#23548+#33322+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#32431+#25991+#26412+#31896+#36148+#31561+#24453+#26399+#38388+#26657+#39564+#25991+#26723+#19982+#36873+#21306+#65292+#24930+#31896+#36148+#19981+#20877+#25226+#20869+#23481+#20889+#38169+#20301+#32622+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-Markdown '+#37197+#23545+#32493+#34892+#20462+#27491+#65292+#21363+#26102+#32534+#36753+#38271+#25991+#26723+#36755+#20837+#24320+#38144+#38477+#20302+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#28304+#30721+#35270+#22270+#25628+#32034+#32531+#23384+#65306+#37325+#22797+#26597+#25214+#19981+#20877+#20840+#31687+#37325+#25195+#65292+#20840+#37096+#21629+#20013+#39033+#25345+#20037+#39640+#20142+#65292+#26367+#25442+#21518+#39640+#20142+#38543+#26032+#20559+#31227+#21047+#26032+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#128027+'[';

Result:=Result+#20462+#22797+']-Mermaid '+#22270+#34920+#28210+#26579+#22833+#36133+#21487+#37325+#35797+#65292+#37325+#35797+#19981+#20877+#34987+#27969+#24335+#28210+#26579+#30340+#26087+#19968+#20195+#32467+#26524+#24178+#25200+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#33041+#22270+#33410+#28857+#36523+#20221+#31283+#23450+#65306+#28145+#23618+#33410+#28857+#24067+#23616+#28418+#31227+#19982+#25552+#31034+#22359+#38169+#20301+#20462+#22797+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20844+#24335+#32435+#20837+#26597+#25214+#39640+#20142+#19982+#25302+#36873+#22797+#21046+#65306+#26597+#25214+#21629+#20013+#35206+#30422+#20844+#24335+#20869+#23481+#65292+#36328+#22359+#36873+#25321+#22797+#21046+#19981+#20877+#20002+#20844+#24335+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#22270+#29255+#21518+#21488+#35299+#30721+#65306+#22823+#22270+#19981+#20877+#38459+#22622+#27491+#25991+#28210+#26579+#65307+#36828+#31243+#22270+#29255+#32531+#23384+#22833+#25928+#32479+#19968+#20837+#21475+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#38405+#35835+#38271+#25991+#28378;

Result:=Result+#21160+#23450+#20301+#25913+#21069+#32512+#32034+#24341+' + '+#20108+#20998+#26597+#25214+#65292+#25302+#21160+#28378+#21160+#26465+#26356+#36319+#25163+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#26032+#29992+#25143+#40664+#35748+#36827+#20837+#21363+#26102+#32534+#36753+#27169+#24335+#65307+#28304+#30721+#35270+#22270+#20351+#29992+#20559+#22909+#29420+#31435+#35760+#24518+#65292+#20004+#31181+#27169+#24335+#20114+#19981+#35206+#30422+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#38190+#30424+#21487+#36798+#19982+#26080+#38556+#30861+#34917+#40784+#65306+#24120+#29992+#25805+#20316+#34917+#38190+#30424+#36335+#24452+#19982+#24120+#39547+#25552+#31034+#65292+#20132+#20114+#25511+#20214+#34917+#33258+#21160+#21270+#21517+#31216+#19982+#28966+#28857+#21453+#39304+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#128230+'['+#20381+#36182+']-Avalonia 12.1.6'+#8594+'12.2.0'+#65307+#33258+#30740+#32452+#20214+#24211+#21319+#32423+' 12.2.0.1'+#65288+#29256+#26412+#32447+#20999+#25442+' 12.2.0.x'+#65292+#39318+#20010+#21457+#24067+#29256+#65289+#65307+'Svg '+#20840+#23478+#26742+#12289+'Mermaider 0.18'+#12289;

Result:=Result+'ReactiveUI 28'+#12289+'SkiaSharp/HarfBuzzSharp '+#26368+#26032+#39044+#35272+#38543+#21319+#65307+#38025+' Avalonia.Skia '+#19982+#20027+#29256+#26412+#19968+#33268+#65292+#20462+#22797+' SVG '+#20256+#36882+#20381+#36182+#25226+' Skia '+#36866+#37197+#23618+#25341+#22312+#26087+#29256+#23548+#33268+#30340+#31867+#22411+#21152+#36733+#23849+#28291+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+'- '+#128295+'['+#24037+#31243+']-'+#32500+#21051+#23448+#32593+#36801+#20837+#26412+#20179+' src/Web '+#21516+#20179+#32500+#25252+#65292+#25991+#26723+' / '+#26356+#26032+#26085+#24535+' / '+#35774+#35745+#21407+#22411+#25913+#21160+#21363+#25913+#21363+#21457+#65288+#37096+#32626+#25913+#25163+#24037+#19978+#20256+#65289+#65307+#25552+#20132+'/'+#25512+#36865+#20998+#23618+#38376+#31105+#33853+#22320+#8212+#8212+'pre-commit '+#31186+#32423+#38745+#24577+#26816+#26597+' + '+#22686+#37327+#32534+#35793+#12289+#20998+#25903+#25512+#36865+#26500+#24314+' + '+#19977+#22871+' xunit'+#12289+'tag '+#20840+#37327+#21457+#24067+#38376+#31105+#19981+#21464+#65307+'UiVerification '+#28436+#31034+#22330+#26223+#26029+#35328+#38543+#38405+#35835+#40664+#35748+#20840+#37327+#24067+#23616+#26356;

Result:=Result+#26032+#65288+#25972+#31687+#29289+#21270+#26367+#20195+#34394+#25311+#21270+#31383+#21475+#35745+#25968+#65289+#12290+#65288+'V2.2.2.0'+#65289+#10+#10+#10+#10+'## V2.2.1.0'+#65288+'2026-11-24'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25991+#20214+#26641+' Git '+#29366+#24577+#26631+#35782+#65288+#21069+#23548+#29366+#24577+#27133+#65292+'VS '+#32463+#20856+#35821+#35328+#65289+#65306+#21463+#31649+#24178+#20928+#25346+#28784+#38145+#12289+#20462+#25913+'/'+#37325+#21629+#21517+#32418+#21246+#12289+#26032+#22686+#32511+#21152+#21495+#12289+#26410+#36319+#36394+#31354+#27133+#65288+#19981+#21463+#31649+#25511+#21363+#26080+#23383+#24418+#65289+#65307+#25991+#20214+#22841+#21482+#32858+#21512+#21464+#26356+#23383+#24418+#12290+#24120+#39547+#37319+#38598+#26381+#21153+#22235+#35302+#21457+#28304+#21047+#26032+#8212+#8212+#24037+#20316+#21306+#24555+#29031+#12289+#25991+#20214+#30417+#25511+#12289+#25991+#26723+#33853+#30424+#12289+'Git '+#21464+#26356+#25805+#20316+#65288+#38754+#26495+#25552+#20132+#19982+' MCP git '+#24037+#20855+#21363+#26102+#36890+#30693+#65292+#25552+#20132+#19981+#25913+#24037+#20316+#21306+#20869+#23481+#20063+#33021+#21363;

Result:=Result+#26102+#28165+#24509+#31456+#65289+#12290+#65288+'V2.2.1.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-Git '+#38754+#26495+#21464+#26356+#34892+#65306+'octicon '+#22270+#26631+' + '+#34892+#32423+#22686+#21024+#32479+#35745+#65288+'+/'+#8722+' '+#32511+#32418+#35745+#25968+#65289+'+ '+#24425+#33394+#29366+#24577+#35789+#21015+#65292+#26367+#25442+#26087+' 18px '+#25551+#36793+#26694+#21152+' 6px '+#33394+#28857+#65307+#34917+' Conflicted '+#20914+#31361+#26144+#23556+#65288+'FileStatus.Conflicted '+#27492+#21069+#34987+#21534+#65289+#12290+#65288+'V2.2.1.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-Git '+#38754+#26495+#20998+#25903+#31649+#29702+#20840+#22871+#65288+#23545+#40784+' GitHub Desktop'+#65289+#65306+#39030+#26639+#21516+#27493+#25353+#38062+#38543+#29366+#24577+#25442+#21160+#20316+#8212+#8212+#26080+#36828+#31243+#12300+#21457+#24067+#20179+#24211+#12301+'/ '+#39046+#20808+#12300+#25512+#36865+' origin '+#8593+'n'+#12301+'/ '+#33853+#21518+#12300+#25289+#21462+' origin '+#8595+'n'+#12301+'/ '+#21516+#27493+#12300+#33719+#21462+' origin'+#12301+#65292+#21516+#27493+#24577+#21487+#28857+#19981+#20877+#31105+#29992+#65307+#20179+#24211+#19979;

Result:=Result+#25289+#22312+#22810+#24320+#30446+#24405+#19982+#38468+#21152+#26681+#38388+#20999+#25442+#65307+#20998+#25903+#19979+#25289+#24102+#31579+#36873+#19982+#19977+#32452+#20998+#32452+#65288+#40664+#35748+'/'+#26368+#36817+'/'+#20854+#20182+#65289+#65292+#26032+#24314+#65288+#21487+#36873+#22522+#20998+#25903+#65289+'/ '+#20999+#25442+' / '+#37325+#21629+#21517+' / '+#22797+#21046+#20998+#25903+#21517+' / '+#21024+#38500+#65288+#30830+#35748+#24377+#23618+#65289+'/ '+#21512+#24182+#21040+#24403+#21069+#20998+#25903+#65307+#26631+#39064+#26639+#26032+#22686+' Git '+#24212+#29992+#33756+#21333+#65288+#20165+' Git '+#27169+#24335+#26174+#31034+#65289+#65307+#25171+' tag / '+#25512+#36865+' tag '+#31227+#21040+#21382+#21490+#25552+#20132+#21491+#38190+#12290+#65288+'V2.2.1.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#38405+#35835+#27169+#24335+' front matter '+#20803+#25968+#25454+#21345+#25913+' GitHub '+#39118+#26684+#38190+#20540+#34920+#65306+#20004+#21015+#38190+#20540+#34920+#12289+#34892+#20998+#38548+#32447+#12289+'tags/categories '+#22278+#35282+#24509+#31456+#65307+#20840+#37096+#25991+#26412+#21487+#36873+#20013+#22797+#21046+#65292+#32435+#20837;

Result:=Result+' Ctrl+C '+#32423+#32852+#12290+#65288+'V2.2.1.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#38405+#35835+#22797+#21046+#38142+#36335+#37325+#26500+#65306+'Ctrl+C '+#32423+#32852+#29983+#25928+#65288+#22359+#20869+#21407+#29983+#36873+#25321+#27492+#21069+#26080+#22768+#22833+#25928+#65289+#65307+#26080+#36873+#21306+#25353+#38190+#19981+#20877+#20828+#24213+#22797+#21046+#25972+#31687+#65307+#40664+#35748+#21491+#38190+#33756+#21333+#36864+#24441+#65288+#23487+#20027+#26174+#24335+#24320+#21551+#26102+#20165+#12300+#22797+#21046+#36873+#20013+#25991+#26412+#12301+#65289+#12290+#65288+'V2.2.1.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#21363+#26102+#32534+#36753+#28378+#21160+#26465+#25302+#19981+#21160+#65306+#31354+#30333+#28857+#20987+#33853+#20809+#26631+#30340+' Tunnel '+#22788+#29702+#22120+#25918+#34892+' ScrollBar '+#25353+#19979+#65292+'thumb '+#24674+#22797+#25302+#21160+#12290+#65288+'V2.2.1.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#36328+#22359+#32534+#36753+#22312+' 650ms '+#25764+#38144+#21512+#24182+#31383+#21475+#20869+#34987+#38745+#40664+#21534+#25481+#65306+#26632+#39030+#19981+#21487+#24310+#20280+#26102+#34917;

Result:=Result+#21387+#29420+#31435+#25764+#38144+#26465+#30446+#65292+#25764+#38144+#19981+#20877+#20002+#22833+#65307+#38468+#22810+#31867+#22411+#22359+#28151+#21512+#22823+#25991+#26723+#21387+#27979+#12290+#65288+'V2.2.1.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#27969+#24335+' Markdown '+#20869+#26680+' front matter '+#20923+#32467+#36829+#32422+#65306+#25991+#26723+#39318+#34892+' --- '+#34987+#20999+#20998+#22120+#25353+#20027+#39064+#20998+#38548+#32447+#20923+#32467+#65292+#36829+#21453+#12300+#21069+#32512+#35299+#26512+#8801+#25972+#31687+#35299+#26512+#12301+#65307+#20462+#22797+#20026+#25972+#22359+#24748+#32622+#21040+#38381+#21512+#34892+#19968+#27425+#20923+#32467+#65288+#35268+#26684+' '+#167+'3.2 F5'+#65289+#12290+#27969+#24335+#31561+#20215+#24615+#27979+#35797+#19982+#22522+#20934+#21516+#27493+#36801+#20837+#26412+#20179+#12290+#65288+'V2.2.1.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#24211+#20869+#23884+' i18n JSON '+#21452+' BOM'+#65306+#25972+#20307+#35299+#26512+#22833+#36133+#36864+#21270+#20026+#21407+#22987+#38190+#21517+#65307+#21093+#38500+#22351+' BOM '+#21152+#20889+#20837+#33258+#26657+#39564+#12290+#65288+'V2.2.1.0'+#65289;

Result:=Result+#10+#10+'- '+#128027+'['+#20462+#22797+']-Win7 AOT '+#25991+#20214+#26641+#21608+#26399+#21047+#26032+#20828+#24213+#65306+'FileSystemWatcher '+#31105+#29992+#21518+#30446+#24405+#21464+#26356+#19981+#24863+#30693+#65307+#25913+#30446+#24405+#25351+#32441+#26816+#26597+#65292+#31283+#24577+#38646+#24320+#38144+#12290+#65288+'V2.2.1.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-Git '+#32593+#32476+#25805+#20316+#20923+#32467+#30028+#38754+#65306+#25512+#36865+'/'+#25289+#21462+'/'+#33719+#21462+#27492+#21069+#22312+' UI '+#32447+#31243+#21516+#27493+#25191+#34892+' LibGit2Sharp '+#20256+#36755+#65288+#21487+#36798+#31186+#32423+#65374+#20998+#38047+#32423+#65289+#65307+#31227+#20837+#21518+#21488+#32447+#31243+#65292+#25353+#38062+#21363+#28857+#21363+#22238+#65292+#23436+#25104+#21518+' toast '+#22238+#25191+#12290+#65288+'V2.2.1.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-Git '+#27169+#24335+#25171+#24320+'/'+#20999+#25442+#30446+#24405+#38754+#26495+#19981+#36319+#38543+#65306+#38754+#26495+#20173+#26174+#31034+#26087+#20179+#24211+#19978+#19979+#25991+#65307+#29616+#35746+#38405+#24037+#20316+#21306+#20999+#25442+#20107+#20214+#37325+#24314+#8212;

Result:=Result+#8212+#25442+#20179+#24211+#26681+#21047+#26032+#38754+#26495+#65292+#38750+#20179+#24211+#30446+#24405+#22238+#21021+#22987+#21270+#33521+#38596+#21306+#65292+#38468+#21152+#26681+#21482+#36827+#20179+#24211+#19979+#25289+#12290+#65288+'V2.2.1.0'+#65289+#10+#10+'- '+#128295+'['+#24037+#31243+']-'+#38376+#31105+#65306+#26356+#26032+#26085+#24535+#31867+#21035+#26029+#35328+#25913+#36890+#37197+#24418+#29366+#26657+#39564+#65288+#27599+#26465+#24517+#39035+#24102+' ['+#31867+#21035+'] '+#26631+#31614+#65292+#31867+#21035+#19981+#20877+#26522+#20030+#36861+#20462+#65289+#65307+'Git '+#24509+#31456+' UI '+#39564+#35777+#22330+#26223+#65288+'git-badges'+#65289+#19982+#31561+#20215+#24615+#27979+#35797+#20837+#24211+#65292+#20840+#37327+' 333+ '+#27979+#35797+#32511+#12290+#65288+'V2.2.1.0'+#65289+#10+#10+'- '+#128295+'['+#24037+#31243+']-'+#38376+#31105+#19982+#22330+#26223+#65306+'popup-layout '+#22330+#26223+#23545+#40784+#26631+#39064+#26639+#12300+'3 '+#24120+#39547+' + Git '+#20165+' Git '+#27169+#24335+#26174+#31034+#12301+#21475+#24452+#65288+'Git '+#39033+#25991+#20214+#27169+#24335+#19979+#25240+#21472+#65292+#19981+#21442+#19982+#24067+#23616+#37327+#27979;

Result:=Result+#19982+#24377+#23618+#36941+#21382+#65289+#65307+'verify-release '+#26412+#22320+#24037+#20214+#36335+#24452+#38543+' temp_files '+#32422+#23450+#20462+#27491+#8212+#8212+#27492+#21069+#26412+#22320+#21457+#24067+#38376+#31105+#22312+' CI '+#20043+#22806+#24517+#22833+#36133+#65288+#24037+#20214+#26681+#20173+#22312+#20179+#20869+' artifacts'+#65289+#12290+#65288+'V2.2.1.0'+#65289+#10+#10+#10+#10+'## V2.2.0.0'+#65288+'2026-11-21'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-Win7 x64 '+#20860+#23481+#65306+'.NET 11 NativeAOT '+#20027+#32447+#26500+#24314+#21487+#22312+' Windows 7 '+#19978+#27491+#24120+#21551+#21160+#36816+#34892+#8212+#8212+'VC-LTL 5.3.1'+#65288+'CRT '+#20174+' UCRT api-set '+#25442+' msvcrt.dll'+#65289+'+ YY-Thunks 1.2.4-beta.2'+#65288+'Win8+ API '+#38142+#25509+#26399+' thunk'+#65289+'+ '+#22443+#29255+' DLL `api-ms-win-core-synch-l1-2-0.dll`'+#65288+'105KB'+#65292+'SRWLock+CONDITION_VARIABLE '+#27169+#25311+' futex'+#65292+#35206+#30422+' libSkiaSharp/av_libglesv2 '+#23448+#26041+#39044+#32534+#35793+#24211+#30340+#27531+#30041+#23548+#20837+#65289+#12290+'PE '+#23548+#20837+#34920+#23454+#27979+' 0 '+#20010+' api-ms '+#27531+#30041;

Result:=Result+#65292+'Win11 '+#19981+#21463+#24433+#21709+#65288+'API Set schema '+#20248+#20808+#65289+#65292+'Win7 x64 '+#30495+#26426+#21551+#21160+#36827+#20837+#20027+#30028+#38754+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#10060+'['+#21024+#38500+']-win7-archive '+#20998+#25903+#27491+#24335+#36864+#24441+#21024+#38500+#8212+#8212+#20027+#32447+#24050+#20860+#23481+' Win7'+#65292+#20923+#32467+#32447+#19981+#20877+#38656+#35201+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#128295+'['+#24037+#31243+']-'+#21457+#24067+#38376+#31105+#65306+'pre-push '+#38057+#23376+#24378+#21046+#26412+#22320+#39564+#35777+#8212+#8212+#25512+#36865+' v* '+#25110+' lib-v* tag '+#26102+#20808+#36305+#19982+' CI '+#21516+#28304+#30340+#26412+#22320+#39564+#35777+#65288+#26500+#24314+' + '+#19977+#22871+' xunit + UiVerification '+#21313+#20108+#22330+#26223+' + win-x64 AOT '+#21457+#24067+' + '+#19977+#22823+' AOT '+#39564+#35777+#22120+#65289+#65292+#22833+#36133+#21363+#38459+#27490+#25512+#36865+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#22806+#35266+#33756+#21333+#23494+#24230+#20999+#25442+#65306+#24050+#25171+#24320+#24377+#23618+#30340+#25511+#20214;

Result:=Result+#38543+#23494+#24230+#21363+#26102+#21464+#23485+#31364+#65288+#23485+#24230+#25913+#36164+#28304+#32465+#23450+#65289+#65292+#20462+#22797+#12300+'Already-open appearance controls update immediately'+#12301+#39564+#35777+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#128196+'['+#25991+#26723+']-'+#26032+#22686+#12298+#21338+#23458+'_Win7'+#20860+#23481+#12299+#65306+#20171+#32461+' .NET 11 NativeAOT Win7 '+#20860+#23481+#30340+#26681+#22240+#23450+#20301+#19982+#19977+#23618+#26041+#26696+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21363+#26102+#32534+#36753+#27599+#38190+#28909+#36335+#24452+#21435+' O('+#20840+#25991+')'+#65306+'`MarkdownLiveTextBuffer` '+#32531+#23384+#20840+#25991+#19982+#32452+#21306+#38388+#65292+#32431+#25991+#26412+#32534+#36753+#21482+#37325+#31639+#34987+#32534+#36753+#32452+#29255+#27573+#24182+#25340+#25509+#22238+#20889+#65288+#26087+#36335+#24452+#27599+#38190+#25972+#31687+' `Write` '+#215+'2'+#8212+#8212+#23487+#20027+#36873+#21306+#22238+#35835+#20877+#24207+#21015+#21270+#19968+#27425+#65289+#12290+#24211+#23618+#22522+#20934+' 229KB/3000 '+#27573+' **1.76 '+#8594+' 0.08 ms/'+#38190+#65288+'22';

Result:=Result+#215+#65289+#12289+#20998+#37197+' 303 '+#8594+' 22 MB'+#65288+'14'+#215+#65289+'**'+#65307+'22KB '+#20998+#37197+' 68 '+#8594+' 4 MB'+#12290+#39034+#24102+#20462+#22797+#22238+#20889+#20445+#30495+#20004+#22788+#39044+#23384+#32570+#38519+#65306+#32452+' canonical '+#25104+#21592+#38388+#19981+#20877+#25554+#31354+#34892+#65288+#32534+#36753+#32039+#21015+#34920+#19981+#20877+#21464+#26494+#25955+#21015+#34920+#65289+#12289+#24341+#29992+#20869+#26631+#39064+#22238+#20889+#20445+#30041+' `##` '+#32423+#21035+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21363+#26102+#32534+#36753+#25490+#29256+#37325+#24314+#35009+#21098+#65306+#24120+#24577+#25171+#23383+#65288+#26080+#36873+#21306+'/'+#26080+#32452+#21512+#36755+#20837+#65289+#36339+#36807+#36880+' span '+#36873+#21306+#20999+#20998+#65292+#26174+#31034+#32531+#20914+#25913+#27744+#21270+#25968+#32452+#65292+'run '+#35299+#26512+#25353+#28304+#30721+#24341+#29992+#32531+#23384+#12290+#25104+#26412+#20998+#35299+#30331+#35760+#65306+'9.7KB '+#27573+#33853+' Parse 0.12ms vs `TextLayout` '+#25972+#20307+#37325+#25490+' 8.0ms'+#65288+#21344+' 98%'+#65289+#8212+#8212+#36880+#34892+#22686;

Result:=Result+#37327+#25490+#29256+#65288+#24046+#24322+#28857+#25152+#22312+#34892+#37325+#25490+#65289+#38656+#33258+#24314+#34892+#32423+#24067+#23616+#24341+#25806+#65292+#21015+#20026+#19968+#26399+#19987+#39033+#21015+#36710+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21363+#26102+#32534+#36753+#25764+#38144+#25509+#20837+#23487+#20027+#21516+#27454+#20998+#32452+#31574+#30053+#65288+'650ms/32 '+#23383+#31526+#24182+#32452+#65289+#19982+#20869+#23384+#39044+#31639+#65288+'200 '+#26465+' + 8M '+#23383+#31526+#21452+#19978+#38480+#65292+#36229+#38480+#20174+#26368+#26087+#20002+#24323+#65289+#65306+#38271+#25991+#26723+#19979+#25764+#38144+#26632+#19981+#20877+#25918+#22823+#21040+' 200 '+#20221+#20840+#25991+#65307+#22806+#37096+#25913+#20889+#33258+#36523+#25104+#32452+#12289+#20854+#21518+#38190+#20837+#21478+#36215+#26032+#32452+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#22806+#37096+#25913+#20889+#23545+#40784+#24335+#26367+#25442+#65306+'`ApplyExternalEdit` '+#25353+#32452+' canonical '+#21069+#32512+'/'+#21518+#32512+#21305+#37197+#65292+#26410+#21464+#32452+#22797+#29992+#27169+#22411+#19982+#35270+#22270;

Result:=Result+#12289+#21482+#37325+#24314+#21463+#24433+#21709+#20013+#27573+#65307+#39044+#35272+#21246+#36873+#20219+#21153+#22238+#20889+#22312+#21363+#26102+#32534+#36753+#24067+#23616+#27492+#21069+#34987+#38745+#40664+#20002+#24323+#65292+#29616+#21516+#26679+#36716+#21457+#24182+#20445+#30041+#32534+#36753+#24577+#12289+#20809+#26631+#19982+#25764+#38144+#21382+#21490+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#21098+#36148+#26495+#36148+#22270+#65306+'Ctrl+V '+#26816+#27979+#21098+#36148+#26495+#22270+#29255+#65288+#36164+#28304+#31649+#29702+#22120+#25991+#20214+#22797+#21046+#19982+#31995+#32479+#25130+#22270+' PNG '+#20301+#22270+#65289+#65292+#25353+#22270+#29255+#20559+#22909+#33853+' `assets/paste-'+#26102+#38388+#25139+'.png` '+#24182+#25554+#20837+' Markdown '+#38142+#25509+#65307+#26410+#21629+#20013+#22270+#29255+#22238+#33853+#40664+#35748+#25991+#26412+#31896+#36148+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#31383+#21475+#20301+#32622+#25345+#20037+#21270+#65306+#35760+#20303+#19978+#27425+#27491+#24120+#24577+#24038+#19978+#35282+#65288+#35774+#22791+#20687+#32032+#65289+#65292+#36328+#23631+'/';

Result:=Result+#25913+#20998+#36776+#29575+#21551+#21160+#22841+#22238+#25152+#22312+#23631+#24149+#24037+#20316+#21306+#20445+#25345+#26631+#39064+#26639+#21487+#36798+#65307+#26080+#35760+#24405+#20445+#25345+#39318+#27425+#21551+#21160+#23621+#20013+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#19977+#22788+' i18n '+#32570+#21475+#65306+#21629+#20196+#38754+#26495+#27700+#21360+#19982+#25353+#38190+#25552+#31034+#12289+#24748+#28014+#24037+#20855+#26465+#35270+#22270+#24509+#26631+#65288+#38543+#25991+#21270+#20999+#25442+#21047+#26032+#65289+#12289+'GitService '+#20845+#26465+#29992+#25143+#21487+#35265+#24322+#24120+#65288+#25913+#31283+#23450+#38169+#35823+#30721+' + UI '+#25353+#30721+#26412+#22320+#21270+#65289+#8212+#8212+#27492+#21069+#20999+#33521+#25991+'/'+#26085+#25991+#21518+#36825+#20123+#30028+#38754+#20173+#26159+#20013+#25991+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#30028+#38754+#23494+#24230+#25509+#20837+#24377+#23618+#20960+#20309+#65306+#35774+#32622+#21345+' 675'+#215+'700'+#12289+#35774+#32622+#24038+#26639+' 147'+#12289+#22806+#35266+#33756+#21333+' 430'+#12289+'Mermaid '+#22270+#37492;

Result:=Result+#28378+#21160+#21306+' 375 '+#25913+#38543+#19977+#26723+#23494+#24230+' '+#177+'6% '+#32553+#25918+#65288+#26032+#22686+#20116+#26522+' `VexUi*` '+#20196+#29260+#65289+#65307+#31227+#38500+#24037+#20855+#24102+#19968+#22788+#36830+#32493+#37325+#22797+#20998+#38548+#32447+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#129529+'['+#28165+#29702+']-'+#31227+#38500+#29366+#24577+#26639+#36864+#24441+#27531+#30041+#27515+#20195+#30721+#65306+'ShellStatusViewModel'+#65288+'DI/'+#26500+#36896+#21442+#25968+'/'+#23646+#24615+#65289+#19982+' VexStatusBadge '+#25511+#20214+#12289+#25511+#20214+#20027+#39064+#21450+#20165+#20854+#20351+#29992+#30340+#35821+#20041+#38190+#65288+'BorderBrush '+#34987+' vex-switch '+#22797+#29992+#20445+#30041+#65289+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#128196+'['+#25991+#26723+']-'+#22522+#20934+#25253+#21578+#30331+#35760+#27599+#38190+#28909+#36335+#24452+#19982+#25490+#29256+#25104+#26412+#20998+#35299+#20004+#36718+#25968+#25454+#65307+#39564+#25910+#25991+#26723+#26032+#22686+#12300+'IME / DPI '+#23454+#26426+#39564+#25910+#28165+#21333+#12301+#65288+#21547+#26412+#36718+#31383+#21475+#20301+#32622+#25345+#20037+#21270+#19982+#21098;

Result:=Result+#36148+#26495+#36148+#22270+#30340+#23454+#26426+#39033+#65289+#65292+#20462+#27491+' '+#167+'7 '+#30028+#38754+#23494+#24230+#34892+#30340+#36807+#26102+#34920+#36848+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+#10+#10+'- '+#128027+'['+#20462+#22797+']-MCP '+#35774+#32622+#12300+#27979+#35797+#36830+#25509+#12301+#25353+#38062+#30333+#23383+#27973+#24213+#19981+#21487+#35835+#65306+'`Button.primary` '+#21452+#22788+#23450+#20041+#32423+#32852+#20914+#31361+#65288+'WorkbenchStyles '+#21482+#38025+#30333+#23383+'+'+#20809+#29615+#12289+'Shell '+#20027+#39064+#23450+#23454+#24515+#24213+#12289+'mcp-pill '+#27973+#24213+#40657+#23383+#20114+#30456+#35206+#30422+#65289+#65292+#25353+#21407+#22411+' `.vex-button.primary` '+#22312+#26368+#39640+#29305+#24322+#24615+#36873+#25321+#22120+#34917+#20840+#23454+#24515+' accent '+#24213+' + accent '+#25551+#36793+' + on-accent '+#23383+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#39044+#35272+#28378+#21160+#20828+#24213+#25913+#22359+#32423+#27604+#20363+#65306+#30446+#26631+#22359+#26410+#29289+#21270+#26102+#25353+#12300+#22359+#32034+#24341+'+'+#22359+#20869+#36827+#24230+#247+#24635+#22359+#25968;

Result:=Result+#12301+#20272+#35745+#65288+#26087+' caretLine/lineCount '+#34892+#25968+#27604+#20363+#22312+#22359+#39640+#24046+#24322+#22823+#26102+#20559+#24046+#21487+#36798+#25968+#23631+#65289+#65307+#24050+#28210+#26579+#22359+#20173+#36208+#31934+#30830+#33853+#28857+#12290+'`PreviewScrollRatio` '+#36864+#24441+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21363+#26102+#32534+#36753+#25764+#38144+#25913+#25805+#20316+#24335+#65306+#32431+#25991+#26412+#38190+#20837+#21387+#22359+#32423+#32763+#36716+#26465+#30446+#65288+#20869+#23384+' O('+#22359+')'+#65289+#65292+#25764+#38144+#30452+#25509+#32763+#22238+#22359+#25991+#26412+#21516+#27493+#35813+#22359+#35270+#22270+#65292+#19981+#20877+#25972+#31687+#37325+#24314+#65307+#32763+#36716+#22833+#36133+#22238+#36864+#25972+#31687+#24555+#29031+#65307+#35270+#22270+#20999+#25442+#32463+#20869+#37096+#26465+#30446+#36890+#36947+#20445+#30041+#31890+#24230+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#10024+'['+#21151+#33021+']-'+#20195+#30721+#22359+#32534+#36753+#24577+#24120+#39547+#65306+#22833+#28966+#19981+#20877+#32763+#22238+#28210+#26579+#24577+#65288+#32534+#36753+#24577+#35270+#35273;

Result:=Result+#19982+#39044+#35272+#21516+#24418+#65292+'Typora '+#23545+#40784+#65289+#65307+'Esc '+#24674+#22797+#36827+#20837+#21069+#20869+#23481+#12289+'Ctrl+Enter '+#26174+#24335+#25552+#20132+#19981+#21464+#65307+'Mermaid '+#28304+#30721+#35206+#30422+#20445+#25345+#32763+#24577+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#10024+'['+#21151+#33021+']-http '+#22270+#29255+#32534+#36753+#24577+#20869+#23884+#65306+#36828+#31243+#22270+#24322+#27493+#21152+#36733+#65288+#30913+#30424+#32531+#23384+'/32MB '+#19978+#38480+'/SVG '+#26629+#26684+#21270+'/GIF '+#39318+#24103+#65289+#65292+#23601+#32490+#37325+#25490+#34917+#32472+#65292+#22833+#36133+' 30s '+#20919+#21364+#65307+#20462+#22797+#22270+#29255+#19981+#21487+#24471+#26102+#27491+#25991+#34987+#36879+#26126+#21344+#20301+#20973+#31354+#28040+#22833+#30340+#32570+#38519+#8212+#8212+#22238+#36864+#26174+#31034+#28304+#30721+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#128196+'['+#25991+#26723+']-'+#26032+#22686+#12298+#27979+#35797+#25991+#26723+#12299+#65288+'docs/'+#27979+#35797+#25991+#26723+'.md'+#65289+#65306+'19 '+#27169+#22359+' 220 '+#20010+#30333+#30418+#25163+#24037+#27979+#35797+#22330+#26223+#65292+#27599;

Result:=Result+#22330+#26223+#21069+#25552+'/'+#25805+#20316+'/'+#39044+#26399+#22235+#27573+#32467+#26500+#65292+#38468+#29615+#22659+#20934+#22791+#12289+#26412+#22320+#26367+#20195+#35774+#26045+#65288+#35064+#20179+#24211+#12289+'MCP JSON-RPC '+#33050+#26412+#65289+#12289+#24555+#25463+#38190+#20840+#34920+#19982+' 18 '+#26465+#24050+#30693+#38480+#21046+#23545+#29031+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#128196+'['+#25991+#26723+']-'+#22522+#20934+#25253+#21578+#30331+#35760+#36880+#34892+#25490+#29256+#35780+#20272+#65288+'Avalonia master '+#20844+#24320+' TextRunCache #21030'+#65292+#21319+#32423+#21518+#23567+#25913+#21160+#25509+#20837+#65307+'12.0.2 '+#26080+#27492+' API'+#65292+#33258+#24314+#34892+#32423+#24341+#25806+#25346+#36215+#65289+#19982+' rope/'+#20196+#29260+#21333+#28304+#21270+'/'+#21363+#26102+#35270+#22270+#26597+#25214+#26367+#25442+#32467+#35770+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21363+#26102+#32534+#36753+#25490+#29256+#25509+#20837+' `TextRunCache` '+#22686+#37327+#37325+#25490+#65288+'Avalonia 12.1.6 '+#36215+' TextLayout '+#30452+#25509+#25509+#21463+#65289+#65306+#27573+#33853+#26411+#23614;

Result:=Result+#36861+#21152+' 13.27 '+#8594+' 4.48 ms/'+#27425+#65288+'3'+#215+#65289+#12289+#20998+#37197+' 4'+#215+' '+#38477+#65307+#22833+#25928+#31574+#30053+#19977+#26465+#65288+#20840+#23616+' shaping '+#31614+#21517+'/'+#21472+#32472+#20960+#20309+#21464+#21270+#20840+#37327+#22833+#25928+#12289+#25991+#26412+#21464+#21270+#22238+#36864+#21040+#33039+#28857+#34892+#39318+#12289+#25991+#26412+#26410+#21464+#19981+#22833+#25928+#65289+#65307+#31561+#20215+#24615+#27979+#35797+#20116+#22330+#26223+#65288+#36861+#21152+'/'+#20013+#25554+'/'+#20013+#21024+'/'+#34892+#20869+#30721+'/'+#22270+#29255+#22238+#36864+#65289+#36880+#23383+#31526+#19968+#33268+#12290+#26356+#27491+#21069+#35780+#65306+'Vex '+#23454+#38469+#24341+#29992+' 12.1.6'+#65288+#21547+#27492+' API'+#65289+#65292+'"'+#24453+#21319+#32423+'"'+#21069+#25552+#19981+#23384+#22312+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#10024+'['+#21151+#33021+']-'+#21363+#26102+#32534+#36753+#22120+#26631+#39064+#23545+#40784+#38543+#25490+#29256+#20027+#39064+#65306+#38405+#35835+#35270+#22270+#24050+#30001+' HeadingRenderer '+#32465+#23450+#23545+#40784+#36164+#28304+#65292+#32534+#36753+#26694+#27492+#21069+#22987+#32456;

Result:=Result+#24038+#23545+#40784+#8212+#8212+#29616+#25353+#25991+#31456+#25490+#29256+#25968+#25454+#65288+'SoftSage '+#31561+#26631+#39064+#23621+#20013+#20027+#39064+#65289+#22312+#25171+#23383+#26102+#21363+#20445+#25345+#23545+#40784+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#128737+'['+#25968+#25454+#20445+#25252+']-'+#27491+#25991+#20445+#23384+#25913+#21407+#23376+#20889+#65306+#25163+#21160+'/'+#33258+#21160+'/'+#21478+#23384+#20026+#32479+#19968+'"'+#20020+#26102+#25991+#20214+'+'+#26367+#25442+'"'+#65292+#26029+#30005+#19981+#20877+#25130+#26029+#21407+#25991+#65307+#33258+#21160+#20445+#23384+#20445+#30041+#29420+#21344+#35835+#26657+#39564+#35821+#20041+#65288+#26657+#39564+#19982+#26367+#25442+#38388+#26497+#23567+#31454+#31383+#30001+#22806+#37096+#20462+#25913+#27969+#31243+#20828+#24213+#65289+#65292+#12300+#20445+#23384+#38750+#20107+#21153+#24615+#12301+#39564+#25910+#39033+#25910+#25947+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#128737+'['+#23433+#20840+']-MCP '+#35775+#38382+#20196+#29260+#38745+#24577+#21152+#23494+#65306+'Windows DPAPI(CurrentUser)/'+#20854+#20182+#24179+#21488+' Base64 '+#20828+#24213+#65292+'dpapi: '+#21069+#32512+#33258+#25551;

Result:=Result+#36848+#12289+#26087+#26126+#25991+#33258+#21160+#36801+#31227+#65307+#25910+#25947+#12300+'Token '+#26410+#20351+#29992+#31995+#32479+#20973+#25454+#24211+#12301+'Windows '+#37096+#20998+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#128737+'['+#25968+#25454+#20445+#25252+']-'+#37197+#32622+#35835+'-'+#25913+'-'+#20889+#21152+#36328+#36827+#31243+#20114+#26021+#65288+'Local\Vex.AppSettings.Write'+#65292+'2 '+#31186+#36229+#26102+#36864+#21270+#65289+#65306+#22810+#23454+#20363+#24182+#23384+#19981+#20877+#20002+#38190+#65292+#12300+#37197+#32622+#21482+#26377+#36827+#31243+#20869+#38145+#12301+#25910+#25947+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#35821+#35328+#33756+#21333+#23485+#24230+#25509+#20837+#23494+#24230+#20196+#29260+#65288+'VexUiLanguageMenuWidth'+#65289+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+#10+#10+'- '+#128230+'['+#20381+#36182+']-'+#20840+#37327+' NuGet '+#21319+#32423+#26680+#26597+#19982+#21319+#32423+#65306+'Semi.Avalonia(.ColorPicker) 12.1.0.2'+#12289+'SkiaSharp 4.159.0-rc/HarfBuzzSharp 15.0.0-rc'+#65288+#37197+#22871+#39044+#35272+#65289+#12289+'CodeWF.Toolkit 1.1.10'+#65307;

Result:=Result+'Markdig/Ursa/Avalonia/AvaloniaEdit/Mermaid/Svg.Skia/PdfPig/ReverseMarkdown/LibGit2Sharp/MCP/AnimatedImage/CSharpMath/TextMateSharp 3.0.0-preview '+#26680+#26597+#22343+#20026+#26368+#26032+#12290+'ReactiveUI.Avalonia '+#20445+#25345+' 12.1.7'+#65288+'14.7.1 '+#20026+' Avalonia 11 '+#26087+#32447+#65306+'TFM net6/net7/ns2.0'+#12289+#20381+#36182+' Avalonia 11'+#65292+#21247+#21319+#65289+#65307+'CodeWF.Avalonia.Controls 12.2.51 '+#22240+' WindowedStackPanel '+#23485+#24230+#22238+#24402+#65288+#37329+#19997+#38592+#21333+#27979+#38025+#20303+' width=0'+#65289+#22238+#36864+' 12.1.6.5'+#65292+#24453+#24211+#20391+#20462+#22797+#12290+'AOT '+#21457+#24067+#35009+#21098+#35686+#21578+' **156 '+#8594+' 135**'+#65292+#38376+#31105+#22522+#32447+#21487+#25910+#32039+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#9989+'['+#39564+#35777+']-'+#21319+#32423+#21518+' NativeAOT '+#19977+#22823+#39564+#35777+#22120+#20840+' PASS'+#65306+'UI '+#26029+#35328+#65288+#21363+#26102+'/'+#28304+#30721+'/'+#38405+#35835+' 64 '+#27425+#28210+#26579+#38646+#25805+#20316+#38169+#35823+#12289+#22823+#32434+#23548+#33322+'/'+#38405+#35835+#31456+#33410+#36890+#36807+#65289+#12289+#24067+#23616;

Result:=Result+#39564+#35777+#65288+#28378+#21160+#39118+#26292+#35270+#21475+#38646+#31354+#30333+#24102+#65289+#12289+#36816+#34892+#26102+#20882+#28895+#65288+#22235+#35821+'/'+#22270+#26631+'/'+#26679+#26412+'/Mermaid 24'+#65289+#65307+'xunit 160+14+62 '+#20840+#32511+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+#10+#10+'- '+#128230+'['+#21457+#24067+']-'+#34917+#40784+#24211+#21253+#19978+#26550+#27969+#27700+#32447+#65306+#36801+#31227+#21518+' Markdown/Lite/Core/MindView '+#22235+#24211+#30340+' NuGet '+#19978+#26550+#38142+#36335+#32570+#22833+#65288+'feed '+#26368+#26032+#20173+#26159+#36801+#31227+#21069+#26087+#24211+#20179+#21457+#30340+' 12.1.6.5/12.2.51'+#65289+#65292+#26032+#22686+' publish-nuget.yml'+#65288+'lib-v* tag '+#35302+#21457+' '+#8594+' pack '+#22235+#24211+' '+#8594+' nuget/login@v1 '+#21487+#20449+#21457+#24067+#65289+#65307+#22235+#24211+#29256+#26412+#32479+#19968+' 12.1.6.9'+#65292+'lib-v12.1.6.9 '+#21457+#24067+#24050+#25104+#21151+#19978+#26550+' nuget.org'+#65288+'Trusted Publishing '+#24050+#20026+' Vex '+#20179+#24211+#37197+#32622+#22235+#21253+#31574+#30053+#65307+'Core '+#20026+#39318+#20010+#21457+#24067+#29256+#26412+#65289+#12290;

Result:=Result+'CodeWF.Avalonia.Controls 12.1.6.9 '+#24050+#19978+#26550+#24182+#21319+#32423+#24341+#29992+#65307+'12.2 '+#31995+#21015+#38169+#35823+#29256+#26412+#32447+#21487+#29992+' libs '+#20179+' unlist '+#36755+#20837+#19979+#26550+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#10024+'['+#21151+#33021+']-'+#21363+#26102+#32534+#36753+#22359+#25302+#25341+#25490+#24207+#65306+#22359+#24748+#20572+#21491+#19978+#35282+#20986+#29616+' '+#10303+' '+#25226+#25163+#65292+#25302+#21160+#26102+' 2px accent '+#25554+#20837+#25351+#31034+#32447+#36319+#38543+#65292+#26494+#25163+#33853+#20301+#65288+#27169+#22411+#31227+#21160+'+'+#25972+#31687+#37325+#24314+#65292+#26631+#39064+#21069+#32622+#35013+#39280+'/'+#24341+#29992+#20998+#32452+#38543+#24207+#21047+#26032+#65289+#65292+#25764+#38144+#26632+#21387+#33853+#20301+#21069+#24555+#29031+#21487+#22238+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#22359+#25302+#25341+#25226+#25163+#25552+#31034+#36208+#24211+#20869+#26412+#22320+#21270+#65288+#26032+#22686+' EditorReorderGripToolTip '+#22235+#35821+#38190+#65289+#65292+#19981+#20877+#30828+#32534+#30721+#20013+#25991+#12290+#65288+'V2.2.0.0'+#65289;

Result:=Result+#10+#10+'- '+#128295+'['+#38376+#31105+']-AOT '+#35009+#21098+#35686+#21578+#22522+#32447+' 156 '+#8594+' 135'+#65288+#21319+#32423+#21518+#23454+#27979+#19979+#38477+#65292+#38376+#31105+#38543+#20043+#25910+#32039+#65289+#12290+#65288+'V2.2.0.0'+#65289+#10+#10+#10+#10+'## V2.1.0.1'+#65288+'2026-11-20'+#65289+#10+#10+#10+#10+'- '+#128230+'['+#21457+#24067+']-'+#36801+#20837+#24211+#29256+#26412+#32447+#20998+#31163+#65306+'Markdown / Markdown.Lite / Markdown.Core / MindView '+#22235+#20010+#24211+#21253+#27839+#29992+' CodeWF.Avalonia '+#30340+' 12.1.6.x '+#29256+#26412+#32447+#65288+#26412+#27425+' 12.1.6.6'+#65289+#65292+#22312+#21508+#24211+' csproj '+#20869+#35206+#20889+#29256+#26412+#65307+#24212+#29992+#26412+#20307+#20445+#25345+#29420+#31435+#29256+#26412+#21495+' 2.1.0.1'+#12290+#65288+'V2.1.0.1'+#65289+#10+#10+'- '+#128230+'['+#21457+#24067+']-'+#24211+#21253+#33258+#24102+#35828+#26126+#25991+#26723+#65306+'Directory.Build.props '+#34917+' PackageReadmeFile / PackageIcon'+#65292+'Markdown '+#19977+#21253+#26032+#22686+#21253+#32423+' README'+#65292+'MindView README '+#20462+#27491+#29256+#26412+#24402+#23646+#24182+#20837+#21253+#20998+#21457+#12290;

Result:=Result+#65288+'V2.1.0.1'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#26356+#26032+#27969+#31243+#22238+#24402+#32511+#28783+#24674+#22797+#65306+#31163+#23631+#39564+#35777+#24037+#31243+#25353+#25991+#20214+#38142+#25509+#32452+#28304+#30721+#65292+#34917+#20837+' ShellUpdateViewModel '+#26032+#20381+#36182+#30340+' UpdateResumeMarker.cs'+#65292+'51 '+#20010+#26356+#26032+#19982+#23433+#35013+#20132+#25509+#22330+#26223+#20840+#37096+#36890+#36807+#12290+#65288+'V2.1.0.1'+#65289+#10+#10+'- '+#128196+'['+#25991+#26723+']-Markdown '+#27969+#24335+#35268+#26684+#65288+#27969+#24335+#35268+#21017+'.md'+#65289+#19982+#24615+#33021+#22522+#32447+#65288+#22522+#20934+#25253+#21578+'.md'+#65289+#38543+#21253+#36801+#20837+' docs/ '+#32500+#25252+#12290+#65288+'V2.1.0.1'+#65289+#10+#10+#10+#10+'## V2.1.0.0'+#65288+'2026-11-20'+#65289+#10+#10+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#22823+#32434+#20391+#26639+#24748+#28014+#24418+#24577+#31227+#38500+#65306+#31364+#31383+'/'+#19977+#35270+#22270+'/'+#32553+#25918+#36807+#31243+#20013+#30340+' 640/1400 '+#23485+#24230+#38408+#20540+#19981+#20877+#25226+#22823+#32434+#20999+#25104+#24748+#28014+#21345+#65292+#28304+#30721;

Result:=Result+#12289+#38405+#35835+#12289+#23548+#22270+#12289+#19977+#35270+#22270+#19982+#20840+#23631+#19968+#24459+#22366+#35774+#20026+#21344+#24067+#23616+#21015+#23485+#65288+'Splitter '+#21487+#25302+' 280'+#8211+'480'+#65289+#65292+#27491+#25991+#21015+#33258+#34892+#35753+#20301+#12290+#65288+'V2.1.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#38405+#35835+#35270+#22270+#35270+#21475+#19979+#27839+#22823+#29255+#31354+#30333+#65306+#31383+#21475+#21270+#34394+#25311+#38754+#26495+#30340+#31383+#21475+#21028+#23450+#25353+#37327+#27979+#21069+#32531+#23384+#39640+#24230+#35745+#31639+#65292+#24310+#36831+#24314+#22359+'/'+#22270+#29255+#21152+#36733+#20351+#19978+#26041+#22359+#21464+#39640+#21518+#30495+#23454+#20301+#32622+#25972+#20307+#19979+#31227+#65292+#35270+#21475+#20869+#26465+#30446+#28431+#29289+#21270+#32780+#12300+#27704+#36828+#29289+#21270+#12301+#30340+#37325+#22359+#30011+#22312+#26356+#36828+#22788+#65288+'5.1C '+#23485+#34892+#20869+#30721+#38271+#25991+#28378+#21160+#21487+#35265+#65289+#12290+#37327+#27979+#21518+#25353+#30495+#23454+#26465+#24102+#39640+#24230+#37325+#25918+#31383+#21475+#21028+#23450+#12289+#28431+#32593+#26465+#30446;

Result:=Result+#24403+#24103+#34917+#29289+#21270+#65288+#19977+#36718+#23553+#39030+#65289+#65292+#25972+#31867+#28418+#31227+#38381+#29615+#22312+#21333+#27425+#37327+#27979+#20869+#65307+#20004+#26032+#21333+#27979+#38025+#20303+#12300+#35270+#21475+#35206+#30422+#19981+#21464+#37327+#12301+#12290+#65288+'V2.1.0.0'+#65289+#10+#10+'- '+#9989+'['+#39564+#35777+']-`--verify-layout` '+#24067+#23616+#30495+#20540+#25506+#38024+#19978+#32447+#65306+#19977+#26723+#31383+#24133+' '+#215+' '+#22235+#31181+#24067+#23616+#26029+#35328+#22823+#32434+#22366+#35774+#19982+#27491+#25991+#36148+#24213+#65292+#38405+#35835+#36339+#31456+'/'+#36880+#23631+'/'+#28210+#26579+#20013+#28378+#21160+#39118+#26292+'/'+#32553+#25918+#31383+#24133+#20840+#31243+#26029+#35328+#35270+#21475+#38646+#31354+#30333+#24102+#65292+#38468+#25972+#31383+#25130+#22270+#12290+#65288+'V2.1.0.0'+#65289+#10+#10+#10+#10+'## V2.0.0.0'+#65288+'2026-11-19'+#65289+#10+#10+#10+#10+'- '+#128257+'['+#37325+#26500+']-Markdown/MindView '+#20116+#24037+#31243+#36801+#20837+#20027+#20179+' src/ '+#24179+#38138+#24182+#32479+#19968+#30446+#24405+#21517+#19982+#24037+#31243+#21517+#20840+#31216+#65288+'CodeWF.Avalonia.*'+#65289;

Result:=Result+#65292+'slnx '+#26032+#22686+' /Tests/ '+#34394+#30446+#24405+#24402+#32452+#27979+#35797+#24037+#31243+#65307+#21363+#26102+#32534+#36753+#25353+' muya/Typora '+#27169+#22411+#23436+#25104+#36335+#32447+#19968+#37325+#26500+#65306+#25286+'/'+#21512+'/'+#36716+#25442+'/'+#32553+#36827+#35821+#20041+#25910+#22238+' Core '+#32431+#36923+#36753+#23618+#65288+'107 '+#21333+#27979+#65289+#65292+#32467+#26500+#25805+#20316+#22686+#37327+#26356+#26032+#65288+#28909+#36335+#24452+#28040+#28781+#25972+#34920+#37325+#24314+#65289+#65292+#32431+#25991+#26412+#22359+#21333+#34920+#38754+#24120+#39547+#65288+#22833+#28966+#19981+#32763+#28210+#26579+#24577+#65289+#12290+#65288+'V2.0.0.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#21363+#26102+#32534+#36753+#34892+#20869+#22270+#29255+#19982+#25968+#23398+#21333+#34920+#38754+#28210+#26579+#65306+'`![alt](url)`/`$...$` '+#25552+#20132+#21518+#20869+#23884+#21472+#32472+#65288+'CSharpMath '+#30690+#37327+#25490+#29256+#65289+#65292+#20809+#26631+#36827+#20837+#35821+#27861+#21306+#38388+#26174+#28304+#30721+#65307+#22359+#39318+#26631+#35760+#36716+#25442+#26063+#65306+'`#`~`###### `'+#8594+#26631+#39064+#12289+'`-/*/';

Result:=Result+#65291+' `'+#8594+#26080+#24207+#12289+'`N./N)`'+#8594+#26377+#24207+#65288+#32534+#21495+#36319+#38543+#36755+#20837+#65289+#12289+'`> `'+#8594+#24341+#29992+#65288+#23884+#22871+#21152+#28145+#65289+#12289+'` ```lang `+'+#22238+#36710+#8594+#22260+#26639+#20195+#30721+#22359+#34917+#20840+#12290+#65288+'V2.0.0.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#21015+#34920+' Tab/Shift+Tab '+#38190+#30424+#32553+#36827+#38477+#32423+#12289+#20195+#30721+#22359+#20869+' Tab '+#32553+#36827+#65288+#36873+#20013+#22810+#34892+#25972+#27573+#65289+#12289+'Ctrl+Click '+#25171+#24320+#38142+#25509+#65307+'Mermaid '+#22270+#37492+#36873+#25321+#22120+#65306+'24 '+#31867+#22270+#34920+#20998+#32452+#32593+#26684+'+'+#24377+#23618+#32463+#20856+' TabControl '+#35270+#35273+#12290+#65288+'V2.0.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#31354+#30333+#25991+#26723+#19977+#23618+#28966+#28857+#32570+#38519+#65306+'SetText '+#32858+#28966+#20808+#20110+#23487+#20027+#37325+#24314+#65288+#28966+#28857+#38543+' ClearItems '+#20002+#22833+#65289+#12289+#20999+#24067+#23616+#21516+#25991+#26412+#30701+#36335+#19981+#27494+#35013+#25346+#36215+#32858+#28966+#12289;

Result:=Result+#21516+#27493+' Focus '+#22312+#21487+#35265+#24615+#20256+#25773+#23436+#25104+#21069+#38745+#40664+#22833+#36133+#8212+#8212+#30495+#23454+#38190+#30424+#22238+#36710+'/'+#25171+#23383+#20840+#38142+#36335+#24674+#22797+#12290+#65288+'V2.0.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#31354+#25991+#26723+#20809+#26631+#19981+#21487+#35265+#65306+#31354+#28304+#30721+#28210+#26579+#36716+#25442+#20135+#20986+#31354+' TextLayout'+#65288+#20809+#26631+' 0 '+#39640+#65289+'+ '+#31354+#25991+#26412+#32534+#36753+#26694+' 0 '+#23485+' + '+#22359+#39640+#22604+#38519+#8212+#8212+#36879+#26126+#31354+#26684+#25745+#34892+#39640+#12289+'MinWidth '+#19982+#23618+#39640+#20828+#24213+#12290+#65288+'V2.0.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20013+#25991+#36755+#20837+#27861+#28608+#27963+#26102+#22238+#36710+#38745+#40664+#22833+#25928+#65306+'IME '+#28608+#27963+#19979+#25353+#38190+#20197+' Key.ImeProcessed '+#21040+#36798+#65292+#25353+' PhysicalKey '+#24402+#19968+#21270+#24674+#22797+#22238+#36710+'/'+#36793+#30028+#23548+#33322+'/'+#21512+#24182+#12290+#65288+'V2.0.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#24341+#29992+#20869;

Result:=Result+#22238+#36710+#32493+#34892+#26029+#20986+#29420+#31435+#24341+#29992+#26694+#65288+'Source '+#26410+#32487+#25215+#65289+#65307+#25991+#20214+#37325+#21629+#21517+#21518+#21015+#34920+#28382+#30041+#26087+#21517+#65288+'RenamedFrom '+#23601+#22320+#26356+#26032+#26641+#33410+#28857+#65289+#65307+#37325+#21629+#21517+#24377+#31383+#21452+#20851+#38381+#38062+#19982+#20027+#25353+#38062+#40657+#23383+#65307+#24037+#20855+#24102+#23485+#26639+#28322+#20986+#35823+#21028+#19982+#36873+#21306+#28014+#26465+#38170+#28857+#20559+#31227+#12290+#65288+'V2.0.0.0'+#65289+#10+#10+'- '+#9989+'['+#39564+#35777+']-107 '+#21333+#27979+#65288+#21547+' muya spec '+#32763+#35793+#19982+#22260+#26639+'/'+#26631+#35760+#36716+#25442+#30697+#38453+#65289+#65307+#30495+#23454+#38190+#30424+#65288+'window.KeyPress '+#28966+#28857+#36335+#30001+#31649+#32447+#65289+#19982+' IME '+#24418+#24577+#25506+#38024+#20837+' fix-regression'+#65307+'vex '+#20840+#37327+' 807 '+#26029+#35328+'+AOT '+#20882+#28895+'+'+#30495+#26426+' PostMessage '+#38142+#36335+#25130+#22270+#39564+#35777+#20840+#32511+#12290+#65288+'V2.0.0.0'+#65289+#10+#10+#10+#10+'## V1.26.0.0'+#65288+'2026-11-17'+#65289+#10+#10+#10;

Result:=Result+#10+'- '+#10024+'['+#26032+#22686+']-'+#21629+#20196+#38754+#26495+#65288+'F1'+#65289+#65306+#20840+#37096+#32534+#36753+'/'+#25554+#20837+'/'+#26684+#24335+'/'+#35270+#22270+'/'+#24110+#21161+#21629+#20196+#30340+#26816+#32034+#19982+#25191+#34892+#65292+#33756+#21333+#25910+#25947+#21518+#30340+#20840+#21629+#20196+#20837+#21475+#65292+#38190+#30424+' '+#8593+#8595+'/Enter/Esc '+#20840+#24490+#29615+#12290+#65288+'v1.26.0.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-Mermaid '+#22270+#37492+#36873+#25321+#22120+#65306+'24 '+#31867+#22270+#34920+#25353+#35821+#20041+#20998+#32452+#32593+#26684+#65292+#32553+#30053+#22270+#30495+#23454+#28210+#26579+#65288+'Mermaider '+#31649+#32447+#65289+#65292+#24037+#20855+#24102+#19982+#21629+#20196+#38754+#26495+#21452+#20837+#21475+#12290+#65288+'v1.26.0.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#20889+#20316+#24037+#20855+#24102+#22235+#32452+#37325+#26500+#65306+#21382+#21490+#65288+#25764+#38144+'/'+#37325+#20570+#65289+'| '+#34892+#20869+#65288+#21152+#31895+'/'+#26012+#20307+'/'+#21024+#38500+#32447+'/'+#39640+#20142+'/'+#34892+#20869+#30721+#65289+'| '+#27573+#33853+#32467+#26500+#65288+#27491+#25991+'+';

Result:=Result+#26631+#39064+' 1~6 '+#26723+#20301+#19979+#25289+'/'+#24341+#29992+'/'+#21015+#34920+#19977+#38190+#65289+'| '+#25554+#20837+#23545+#35937+#65288+#38142+#25509+'/'+#22270+#29255+'/'+#34920+#26684+'/'+#20195+#30721+'/'+#20844+#24335+'/'+#22270+#37492+'/'+#20998+#21106+#32447+'/'+#33050+#27880+#65289+'| span '+#19977+#38190+#12290+#65288+'v1.26.0.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#28304+#24341+#29992+#26550+#26500+#65306+#33258+#30740+#24211+#65288+'CodeWF.Avalonia/CodeWF.Toolkit'+#65289+#20197+' libs/ submodule '+#28304+#24341+#29992+#21442+#19982+#32534+#35793+#65292+'Vex '+#19981+#20877+#28040+#36153+#33258+#30740+' NuGet '+#21253+#65307+'CI '+#20004+#20010+#26500+#24314+' workflow '+#26816+#20986+' submodule'+#65307+'NuGet '+#25171+#21253+#38477+#32423+#20026+#24211+#21457+#24067+#31649+#36947+#65288+#20379+' Vox '+#19982+#22806+#37096+#28040+#36153+#32773+#65289+#12290+#65288+'v1.26.0.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#33756+#21333+#25910+#25947+' 6'+#8594+'3'+#65288+#25991+#20214+'/'+#35270+#22270+'/'+#24110+#21161+#65289+#65306+#32534+#36753+'/'+#25554+#20837+'/'+#27573+#33853+'/'+#26684+#24335+'/'+#24037+#20855+#36864;

Result:=Result+#24441+#8212+#8212+#24179+#21488+#22797+#21046+#24182+#20837+#12300+#25991+#20214+#8594+#23548+#20986+#12301+#23376+#33756+#21333+#65292+#33258+#21160+#37197+#23545+#24402+#12300+#35270+#22270+#12301+#65292+#19982+#21407+#22411+' 1117 '+#25913+#29256+#36718+#23545+#40784+#12290+#65288+'v1.26.0.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-AOT '+#21457+#24067+#21551+#29992+#23610+#23544+#20248+#21270+#20559+#22909+#19982+#21516+#24418+#26041+#27861+#20307+#25240+#21472+#65307+#24067+#23616+#38170+#28857+' parity '+#24230+#37327+#19978+#32447+#65288+#21407+#22411+' layout-anchors '+#177+'2px '+#32467+#26500+#27604+#23545+#65292+#20687+#32032+#20998+#20445+#30041+#20026+#30417+#25511+#25253+#34920+#65289+#12290+#65288+'v1.26.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-MSIX '+#29992+#25143+#21253+#35823+#24102+#35843+#35797+#31526+#21495+#65306+#22797+#21046+#21457+#24067+#30446+#24405+#26102+#36807+#28388+' .pdb/.dbg'+#65292+#23545+#40784+#23433+#35013+#22120+#19982+' deb/dmg '+#21475+#24452+#12290+#65288+'v1.26.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-`--git-run` '+#22235+#21442+#24418+#24577+#65288+#20179+#24211+'+'+#21160+#20316+'+'+#21442;

Result:=Result+#25968+#65289+#26410+#34987+#35299+#26512+#65306+'tag/push-tag '+#21160+#20316+#19981+#21487+#36798+#65292+#33853+#31354+#25289+#36215+#23436+#25972+' GUI '+#24120+#39547+#31561+#24453+#65307+#34917+#27169+#24335+#21518+#21019+#24314+'/'+#25512+#36865+#36890+#36947+#25506+#38024+#20840+#36890+#12290+#65288+'v1.26.0.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-AOT '+#35009+#21098+#21578+#35686+#22522+#32447+' 135'+#8594+'156'+#65306+#28304+#32534+#35793+#20351+#24211+#20195+#30721+#21453+#23556+#27880+#35760+#32570+#21475+#26174+#24418+#65288+#21253+#28040+#36153+#26102+#20195+#34987+#21253+#36793+#30028+#36974+#34109+#65289+#65307+#19979+#27425+#21015+#36710+#34917+#27880+#35760+#25910+#25947+#12290+#65288+'v1.26.0.0'+#65289+#10+#10+'- '+#9989+'['+#39564+#35777+']-'+#20845+#27169+#24335+' harness'+#65288+'vex/desktop-parity/elements/git-real/layout-parity/prototype-chrome'+#65289+#20840+#32511+#65307+'AOT '+#21457+#24067+#20135+#29289+' --verify-runtime '+#36890+#36807+#12290+#65288+'v1.26.0.0'+#65289+#10+#10+#10+#10+'## V1.25.0.0'+#65288+'2026-11-16'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-Git '+#38754+#26495+#12300+#25918+#24323+#26356+#25913;

Result:=Result+#12301+#21491+#38190+#30830+#35748+#27969+#65306+#21463+#36319+#36394+#25991+#20214+#36824+#21407+#12289+#26410+#36319+#36394+#25991+#20214+#31227+#38500+#65292+#32479+#19968+#21024+#38500+#30830+#35748+#28014+#23618+#25318+#25130+#12290+#65288+'v1.25.0.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#20559+#22909+#35774+#32622+' Git '+#39029+#25903+#25345+#37197+#32622+#25552+#20132+#36523+#20221+#65288+#29992+#25143+#21517+'/'+#37038+#31665+#65289+#65306+#20179+#24211+#36523+#20221+#32570+#22833+#26102+#25552+#20132+#33258+#21160+#34917+#37197+#20179+#24211+#32423+' user.name/email'+#65292+#19981+#20877+#38459+#26029+#26032+#29992+#25143+#39318+#27425+#25552+#20132+#12290+#65288+'v1.25.0.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-MCP '+#26032+#22686+' vex_git_pull '+#24037+#20855+#65288+#24555+#36827+#25289+#21462+#24182+#22238+#25253+#21512+#20837+#25968+#65289+#65307+'vex_git_push/tag '+#25509+#20837+#24050+#23384+' PAT'+#65292+'HTTPS '+#31169+#26377+#20179+#24211+#32463+' MCP '+#25512+#36865+#21487+#29992+#12290+#65288+'v1.25.0.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-Git '+#38754+#26495+#35270+#35273+#23618+#27425+#65306+#39030+#26639;

Result:=Result+#20998+#21306+#24213+#33394+#24418+#25104+#22836+'-'+#20307+#20004+#27573+#24335+#12289+#39029+#31614+#36873+#20013+' pill '+#24213+#12289+#29366+#24577+#26631+#24535+#21516+#33394+#28129+#24213+#22235+#24577+#21487+#20998+#12289+#25552+#20132+#25353+#38062+#21246+#32447+#22270+#26631+#12289+'diff '+#21024+#38500+'/'+#19978+#19979+#25991+#27491+#25991+#24369+#21270+#12289+'hunk '+#22836+#24378+#35843+#33394+#12289+'diff '+#27178+#21521+#28378+#21160+#24674+#22797+#21407+#22411+#21512+#21516+#12290+#65288+'v1.25.0.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20998+#25903+#25353+#38062+#24674+#22797+#21407+#22411+#19977+#39033+#19979+#25289+#65288+#25171+' tag'+#8230+'/'+#25512+#36865+' tag'+#8230+'/'+#20998+#25903+#31649+#29702+#65289+#65292+'tag '+#34920+#21333+#39044+#32622+#21516+#26102+#25512+#36865+#21246+#36873+#65307+'tag '+#21517+#31216+#27491+#21017+#26657+#39564+#19982+#26080+#25552+#20132+#25318+#25130+#12290+#65288+'v1.25.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-Git '+#22522+#24231+#20849+#20139+#20179+#24211+#21477+#26564+#34987+' HasCommits/HasIdentityGap/EnsureIdentity '+#20197+' using '+#35823+#37322+#25918+#65288+'LibGit2Sharp ';

Result:=Result+#23545+#35937+#24050+#37322+#25918+#24322+#24120+#65292+'GUI '+#25552+#20132+#19982+' --git-run tag '+#21160+#20316+#19981+#21487+#29992+#65289+#65307+'--git-run tag '+#21160+#20316+#25913+#31561+#24453+#30495+#23454+#23436+#25104+#65292+#22833+#36133+#36879+#20986+#32780+#38750+#26080+#26465+#20214+#25253+#25104+#21151+#12290+#65288+'v1.25.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#21407+#22411+#21024+#38500+#29366+#24577+#23383+#24418+#25439+#22351+#65288+'"2"'+#8594+#20943+#21495+#65289+#19982+' git-chip '+#32570+#22833+#26679+#24335+#65288+#39030+#26639+#29366+#24577+#33455+#29255+#28210+#26579+#20026+#35064+' span'+#65289+#65292+#26679+#24335+#20107+#23454+#28304+#22238+#24402+#12290+#65288+'v1.25.0.0'+#65289+#10+#10+'## V1.24.1.0'+#65288+'2026-11-16'+#65289+#10+#10+#10+#10+'- '+#9889+'['+#20248+#21270+']-AOT '+#21457+#24067+#21551+#29992+#23610+#23544+#20248+#21270+#20559+#22909+#19982+#21516+#24418+#26041+#27861+#20307+#25240+#21472+#65306+#20027+#31243+#24207+' 186.1MB'+#8594+'177.0MB'+#65288+#32422+' -5%'+#65289+#65292+#35009+#21098+#21578+#35686+' 135 '+#26465+#25345+#24179+#22522+#32447+#65292+#38376+#31105+#19982+#36816+#34892+#26102+#20882;

Result:=Result+#28895+#20840+#32511+#12290+#65288+'v1.24.1.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-MSIX '+#29992+#25143+#21253+#35823+#24102+#35843+#35797+#31526+#21495+#65306+#22797+#21046+#21457+#24067+#30446+#24405+#26102+#36807+#28388+' .pdb/.dbg'+#65288+#23545+#40784+#23433+#35013+#22120+#19982+' deb/dmg '+#21516+#19968+#21475+#24452+#65289+#65292+#29992+#25143+#21253+#19981+#20877+#22810+#32972+#36817+' 900MB '+#26080+#29992+#25991+#20214+#12290+#65288+'v1.24.1.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-`--git-run` '+#22235+#21442+#24418+#24577+#65288+#20179+#24211+'+'+#21160+#20316+'+'+#21442+#25968+#65289+#26410+#34987+#35299+#26512+#65306+'tag/push-tag '+#21160+#20316+#19981+#21487+#36798+#65292+#22235+#21442+#35843+#29992+#33853+#31354+#25289+#36215+#23436+#25972+' GUI '+#24120+#39547+#31561+#24453+#65307+#34917+#27169+#24335+#21518+#21019+#24314+'/'+#25512+#36865+#36890+#36947+#25506+#38024+#20840+#36890+#12290+#65288+'v1.24.1.0'+#65289+#10+#10+#10+#10+'## V1.24.0.0'+#65288+'2026-11-16'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-Git '+#31649+#29702+#38754+#26495+#65306+'GitHub Desktop '+#24335+#25991+#20214+'/Git '+#21452+#27169+#24335;

Result:=Result+#12289+#21464+#26356+'/'+#21382+#21490+#21452+#39029+#31614+#12289+'Unified/Split '+#21452+' Diff'+#12289+#21246+#36873+#25552+#20132+#12289+'tag '+#21019+#24314+#19982+#25512+#36865+#12289+#28378+#21160+#20998+#39029+#12289+#21491+#38190+#12300+#25171+#24320+#25152+#22312+#30446+#24405+#12301+#12289+'diff '+#34892+#32423+#34394+#25311+#21270+#28210+#26579+#12290+#65288+'v1.24.0.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-MCP '+#26032+#22686+' vex_git_status/commit/push/tag '+#22235+#24037+#20855+#65307+#26032+#22686+' --git-run '+#25191+#34892+#36890+#36947+#65288+'Vex '+#31243+#24207+#20316+#20026+#20179+#24211+' git '+#25805+#20316+#32479+#19968+#20837+#21475+#65289+#12290+#65288+'v1.24.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-NativeAOT '+#21457+#24067+#29256+#27983+#35272+#21382+#21490+'/'+#20889+#25991+#20214+#38543+#26426+#23849+#28291+#65306+'LibGit2Sharp Diff '+#29983+#25104+#31649+#32447+#22312+' AOT '+#25243+#26080+#26632+' NRE'+#65288+'fail-fast'+#65289+#65292+#25913+#25176+#31649+' Myers diff '+#23454+#29616+#65307+#20179+#24211+#21477+#26564+#25913+#24120+#39547+#22797+#29992+#12290+#65288+'v1.24.0.0'+#65289+#10+#10+'- '+#128027+'[';

Result:=Result+#20462+#22797+']-FileSystemWatcher '+#20107+#20214+#31649+#32447+' AOT '+#38543+#26426+' NRE'+#65306+'AOT '+#21457+#24067+#31105+#29992+#20107+#20214+#30417+#25511+#65292+#25991+#20214+#21015+#34920+#20381+#36182+#25171+#24320+#25195+#25551+#19982+#25163+#21160+#21047+#26032+#12290+#65288+'v1.24.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20840+#23616+#26410+#22788+#29702+#24322+#24120+#33853+#30424+' %LocalAppData%/Vex/crash/'+#65288+'AOT fail-fast '+#26080+#20107+#20214+#26085+#24535+#25176+#31649+#26632+#65292+#19977+#38057+#23376+#20828+#24213+#65289+#12290+#65288+'v1.24.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-Git '+#38754+#26495+#32454+#33410+#65306+'Split '+#35270+#22270+#19981+#26174+#31034+#12289+#28857+#20987+#21464+#26356+#21015+#34920+#21345+#39039+#65288+'LCS '+#34892+#25968+#36864+#21270+'+'+#21518+#21488+#37319+#38598+#65289+#12289+#21015+#34920+#23383+#20307+#23545+#40784+#25991+#20214+#21015+#34920+#65288+'12.5 '+#19981+#21152+#31895+#65289+#12289+#24038+#21491+#20998+#38548+#21487+#25302+#25341+#12289+#21382+#21490+#28378+#21160+#20998+#39029+#12289+#24341+#23548+#32858+#20809+#36319+#31227+#26631+#39064+#26639+#12290;

Result:=Result+#65288+'v1.24.0.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#27979+#35797+#26694+#26550+#36801+#31227+' xunit.v3 4.0.3'+#65288+'MTP '+#21487+#25191+#34892+' runner'+#65292+#36864+#24441+' Test.Sdk '+#19982+' VSTest runner'+#65289+#12290+#65288+'v1.24.0.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21407+#22411+#21516+#27493+#20998+#25903+#19979+#25289+#19982+' tag '+#24377+#23618+#12290+#65288+'v1.24.0.0'+#65289+#10+#10+'- '+#9989+'['+#39564+#35777+']-AOT '+#21452+#22330+#26223+#65288+#38754+#26495+#20132+#20114+'/'+#30495+#23454+#20179+#24211+#36880+#25552+#20132+#28857+#20987+#65289+#20840+#32511+#36827+#20837+#21457+#24067+#12290+#65288+'v1.24.0.0'+#65289+#10+#10+#10+#10+'## V1.23.1.0'+#65288+'2026-11-12'+#65289+#10+#10+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#35774+#32622+#20559+#22909+#23548+#33322+#26631+#31614+#23383+#21495+#25509+#23494+#24230+#20196+#29260+#65288+'11-03 '+#37325+#26500+#35823+#21024+' 14/21 '+#26412+#22320+#20540+#33268+#25481+#22238+#32487+#25215+#65292+#19977+#26723+#23494+#24230+#32852+#21160+#24674+#22797+#65289+#12290+#65288+'v1.23.1.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#25918+#22823+#23545+#35805;

Result:=Result+#26694+#22312+#20999+#25991+#26723+'/'+#20999+#24067+#23616+#26102+#33258+#21160+#20851+#38381+#65292+#36974+#32617+#19981+#20877+#28382+#30041+#25377+#20303+#26032+#20869+#23481+#65288+#38543+#24211+' 12.1.6.4'+#65289+#12290+#65288+'v1.23.1.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20381+#36182+#21319+#32423+#65306+'.NET 11 GA '+#19977+#20214+#65288+'Extensions DI/Logging'+#12289+'System.Drawing'+#65289+#12289+'SourceLink GA'+#12289+'TestSdk 18.12'+#12289+'CodeWF.Avalonia 12.1.6.4'+#65288+#21547+' Mermaider 0.16'+#65289+#12290+#65288+'v1.23.1.0'+#65289+#10+#10+#10+#10+#10+#10+#10+#10+'## V1.23.0.0'+#65288+'2026-11-11'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#38405+#35835+#35270+#22270+#28857+#20987+#22270+#29255+#19982+' Mermaid '+#22270+#34920+#24377+#20986+#25918+#22823+#23545+#35805+#26694+#65288+'Esc/'+#28857+#36974+#32617+#20851+#38381+#65292+#26126+#26263+#20027+#39064+#36319+#38543+#65292+#21345+#29255+#24213+#33394+#20828+#24213+#38142+#20445+#35777+#19981+#36879+#24213+#65289+#65307+#21363+#26102+#32534+#36753+#28857+#20987+#22270+#29255+#19981+#20877+#28040+#22833+#65292+#22270+#19978+#26041+#23637+#24320+#28304+#30721+#26694;

Result:=Result+#23454+#26102+#39044+#35272+#65288+'Typora '+#24335+#65292+'Enter/'+#22806+#28857+#25552+#20132+#12289+'Esc '+#21462+#28040+#65289+#12290+#65288+'v1.23.0.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25991+#20214+#26641+#21491+#38190+#26032+#22686+#12300+#22797+#21046+#36335+#24452+#12301+#65306+#26641+#24418+'/'+#21015+#34920+#20004+#35270+#22270+#23545+#25991+#20214+#39033+#22797+#21046+#23436+#25972+#32477+#23545+#36335+#24452+#24182+' toast '+#21453+#39304+#12290+#65288+'v1.23.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-MCP'+#12300+#27979+#35797+#36830+#25509+#12301+'HTTP 406'+#65306+#34917+' Accept '+#21452+#23186+#20307+#31867+#22411+#65288+#23448+#26041+' SDK '+#25353+' Streamable HTTP '+#35268+#33539+#24378+#21046+#26657+#39564+#65289+#12290+#65288+'v1.23.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#21319+#32423+' CodeWF.Avalonia 12.1.6.3'+#65306+#32479+#19968+#25991+#26412+#25552+#31034+#23485+#39640+#30830+#23450+#24615+#38025+#27515+#65288+#26681+#27835+#26368+#36817+#25991+#20214+#25552+#31034+#21333+#34892+#30828+#35009+'/'+#21482+#26174+#31034+#30424+#31526+#30340+#24377+#31383+#39318+#27979+#31454+#24577+#65289+#65307;

Result:=Result+#34920+#26684+#21333+#20803+#26684+#23383+#21495+'/'+#34892+#39640+#19982+#27491+#25991+#21516+#28304+#65307+#38405+#35835+#24577+#22270+#34920+'/'+#23186+#20307+#20132+#20114+#20998+#27835+#65307+#22270+#29255+' Typora '+#24335+#28304+#30721+#32534+#36753+#20837+#24211+#12290+#65288+'v1.23.0.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21024+#38500+' App '+#20391+#34920+#26684+#23383+#21495+#29420+#31435+#26723+#65288+'BodySize'+#215+'0.75'+#65289+#65292+#25490+#29256+#26723+#20301+#20999+#25442+#20840+#31449+#19968+#33268+#12290+#65288+'v1.23.0.0'+#65289+#10+#10+#10+#10+'## V1.22.0.0'+#65288+'2026-11-11'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-MCP '+#26381+#21153+#21327+#35758+#23618+#36801+#31227+#23448+#26041+' C# SDK'+#65288+'ModelContextProtocol.AspNetCore 2.4.0'+#65289+#65306+#36827+#31243+#20869+' Kestrel '+#25215+#36733+' Streamable HTTP'+#65292+#25569+#25163+#12289+#20250+#35805+#20998+#37197+#12289+#21327+#35758+#29256+#26412+#21327+#21830+#30001+#23448+#26041+#20256+#36755+#25509+#31649+#65288+'Stateful '+#20250+#35805+' + Bearer '+#37492+#26435+#29031+#26087+#65289+#65307+#24037+#20855+'/'+#36164+#28304+#19994+#21153+#20998+#21457;

Result:=Result+#19982+#20889+#20837+#30830+#35748+#12289+#35843+#29992+#23457+#35745+#19981+#21464+#65292+'stdio '+#26725+#21319+#32423+#20026+#25658+#24102+#20250+#35805+#19982+#21327+#35758+#29256+#26412+#22836+#12289+#25903+#25345+' SSE '+#24103+#35299+#21253+#12290+#65288+'v1.22.0.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21319+#32423+' CodeWF.Avalonia 12.1.6.2'+#65306+#35937+#38480+#22270+#32479+#19968+#21270+#20808+#20110+' CSS '+#21464+#37327+#20869+#32852+#25191+#34892+#65288+'12.1.6.1 '+#39034+#24207+#32570+#38519+#20462+#22797+#65289+#65307+'AOT '+#35009+#21098+#21578+#35686+#22522+#32447+#19979+#35843+' 149'+#8594+'135'+#12290+#65288+'v1.22.0.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20999+#25442+#27969+#21462+#28040+#25353+#38062+#26174+#24335+' 32 '+#39640+'/16 '+#22278+#35282+#12289+#36864+#20986+#27969+#32500+#25345+' 36/18'+#65288+#19981+#20877+#20381+#36182+' DataContext '+#26102+#24207+#65289+#65307+#35937+#38480+#22270+#26029+#35328+#25913+#21516+#33394+#31995+#23481+#24046+#21475+#24452+#65307+'harness '+#36319+#19978+#38405+#35835+#25910+#20391+#26639+#34892+#20026+#12290+#65288+'v1.22.0.0'+#65289+#10+#10+#10+#10+'## V1.21.4.1'+#65288;

Result:=Result+'2026-11-10'+#65289+#10+#10+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#36319+#38543+#19978+#28216+' Avalonia 12.1.6 '+#19982+' CodeWF.Avalonia 12.1.6.1'+#65288+'Avalonia '+#23448+#26041+#20840+#23478+#26742+#21516+#27493+#65307+'Prism '+#19982+' TreeDataGrid '+#29256+#26412+#19981+#21464+#65289+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#37197+#33394+#30446+#24405+#38543+#24211+' 12.1.6.1 '+#21516+#27493+#37325+#29983+#25104+#12290+#10+#10+#10+#10+'## V1.21.4.0'+#65288+'2026-11-10'+#65289+#10+#10+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#21319+#32423+' CodeWF.Avalonia 12.1.5.11'+#65306+#35937+#38480+#22270+#32479+#19968+#21270+#37197+#33394+#26041+#21521+#20462+#27491+#8212+#8212+#22235+#26684+#32479+#19968+#20026+#27973+#24378+#35843+#33394+#24213+#19982+#24378+#35843+#33394+#25551+#36793+#65288+#19978+#19968+#29256+#35823+#29992+#36235+#36817+#24213+#33394+#30340+#20013+#24615+#22635+#20805+#65292+#35266+#24863+#36817+#20046+#26080+#22635+#20805+#65289+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#37197+#33394+#30446+#24405+#38543+#24211+' 12.1.5.11 '+#21516+#27493+#37325+#29983+#25104+#12290+#10+#10+#10+#10+'## V1.21.3.0'+#65288+'2026-11-10'+#65289;

Result:=Result+#10+#10+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#26368+#36817+#25171+#24320+#25991+#20214+#24748+#20572+#25552+#31034+#26174+#31034+#23436+#25972+#36335+#24452+#19988+#33258+#21160+#25240+#34892+#65292+#19981+#20877+#34987+#23631+#24149+#36793+#32536+#35009+#20999+#65307+#33756+#21333+#39033+#24674+#22797+#12300+#25991+#20214+#21517+' - '+#29238+#30446+#24405+#12301+#25991+#26696+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#21319+#32423+' CodeWF.Avalonia 12.1.5.10'+#65306+#23548+#22270+#33410+#28857+'/'+#25240+#21472+#38062+#25552+#31034+#25913+#32479+#19968+#25991+#26412+#25552+#31034+#65288+#26263+#33394+#19981+#20877+#40657+#24213+#21333+#34892+#35009+#20999+#65289+#65307+#35937+#38480+#22270+#28210+#26579+#23545+#40784+#21407+#22411+#65288+#22235+#26684+#21516+#33394+#27973+#24213+#12289+#28165+#26224+#25551+#36793+#12289+#30452+#35282+#65289+#65307+#25552+#31034+#25240+#34892+#26412+#22320+#38480+#23485+#20445+#38505+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21407+#22411+#37197+#33394+#30446+#24405+#38543+#24211+' 12.1.5.10 '+#21516+#27493+#37325+#29983+#25104+#12290+#10+#10+#10+#10+'## V1.21.2.0'+#65288+'2026-11-10'+#65289+#10+#10+#10+#10;

Result:=Result+'- '+#128027+'['+#20462+#22797+']-'+#21319+#32423+' CodeWF.Avalonia 12.1.5.9'+#65306+#28304+#30721+#32534+#36753+#22120+#12300+#20195+#30721+#33258+#21160+#25442+#34892+#12301+#24320+#20851+#30495+#23454+#29983+#25928+#8212+#8212+#20851+'='+#27178+#21521+#28378+#21160+#12289+#24320+'='+#36719+#25442+#34892+#65288+#27492+#21069+' AvaloniaEdit '+#36824+#21407+#30828+#32534+#30721+#27178+#28378+#22522+#20934+#65292+#24320+#20851+#27704+#36828+#26080+#25928+#65289+#65307+#23548+#22270+#21487+#35835+#36866+#37197+#22402+#30452+#36319+#38543+#32534+#36753+#34892+#25152+#22312+#31456+#33410+#65292+#39318+#35270+#19981+#20877+#32553+#21040+#20840+#35980+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#23548+#22270+#21021+#22987+#35270+#37326+#25913+#20026+#21487+#35835+#36866+#37197+#65288+'75%~100%'+#65292+#26681+#33410+#28857+#38025+#24038+#65289+#65292+#12300+#36866+#24212+#30011+#24067+#12301+#25353+#38062+#20445+#30041+#20840+#35980+#65307+#23610+#23544+#21464+#21270+#37325+#36866+#37197+#20445+#25345+#23545+#28966+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20559+#22909+#35774+#32622+#23548+#33322+#36873+#20013+#39033+#25991+#23383+#25913+#25991+#23383+#32423;

Result:=Result+#24378+#35843+#33394+#65288+#23545+#27604+#24230+' '+#8805+'4.5:1'+#65289+#65292+#38543+#20061+#22871+#37197+#33394+#19982+#26126+#26263+#20027+#39064+#33258+#21160+#27714+#35299+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21407+#22411+#19982+#23454+#29616+#21516+#27493+#35780+#23457+#23450+#29256+#65306+#28304+#30721+#38271+#34892+#21475+#24452+#65288+#40664+#35748+#27178+#28378+#65289+#12289+#26263+#33394+#25240+#21472+#38062+'/'+#21344+#20301+#31526+#21487+#35265+#24615+#12289+#30011+#24067+#22806+#24189+#28789+#28857+#20987+#21306+#28165+#29702+#65307+#35774+#35745+#23548+#33322+#31227+#38500+#26410+#20351+#29992+#30340+#30011+#24266+#20004+#39029+#24182+#28165+#29702+#20840+#37096+#24341+#29992+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21407+#22411+' i18n '+#20840+#37327+#25910+#21475+#65288+#20559+#22909+#35774+#32622+'/'+#26356+#26032+#24377+#31383+'/'+#31456+#33410+#19982+#23548+#22270+#24037+#20855+#26465+'/'+#24067+#23616+#20999+#25442+'/'+#29366+#24577+#23383+#25968+#32422+' 160 '+#22788+#65289+#65292+#26032+#22686+' en-US '+#30028+#38754+#22771+#23618+#26080+#20013+#25991+#27531+#30041+#38376+#31105+#19982+#29983+#25104+#20196+#29260+#23545;

Result:=Result+#27604+#24230+#38376+#31105+#12290+#10+#10+#10+#10+'## V1.21.1.5'+#65288+'2026-11-10'+#65289+#10+#10+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#26631+#39064+#26639+#26356+#26032+#33647+#20024+#38477+#32423+#20026+#24189+#28789+#26679+#24335+#65288+#24378+#35843+#33394+#36719+#24213+#12289+#25551+#36793+#19982+#22278+#28857+#65289+#65292+#19981+#20877+#20197+#23454+#24213+#25250+#21344+#20027+#25805+#20316+#28966+#28857+#65307+#19979+#36733+#36827+#24230+#24577+#20445+#25345+#23454+#24213+#35835+#25968+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#36827+#20837+#38405+#35835+#27169+#24335+#33258+#21160+#25910+#36215+#25991+#20214+#23548+#33322+#65292+#22238+#21040+#32534+#36753+#25110+#23548+#22270+#24674+#22797+#21407+#29366+#65307+#38405+#35835+#26356+#19987+#27880+#65292+#25163+#21160+#23637+#24320+#19981+#21463+#24433+#21709+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#23548+#22270+#32553+#25918+#22366+#26032+#22686+#12300+#22238+#21040+#20013+#24515+#12301+#25353+#38062+#65306+#20445+#25345+#24403+#21069+#32553+#25918+#25226+#26681+#33410+#28857+#24102+#22238+#35270+#21475+#20013+#24515+#20559+#24038+#65292+#24179+#31227+#30011+#24067+#21518+#19981;

Result:=Result+#20877+#36855+#22833+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20559+#22909+#35774+#32622+#12300+#20572+#27490+#36755+#20837+#21518+#20445+#23384+#12301+#38543+#12300+#33258+#21160+#20445+#23384+#12301+#24320+#20851+#32852+#21160+#31105+#29992+#65292+#32534+#30721+#19982+#25442+#34892+#31526+#38543+#12300+#26032+#25991+#26723+#40664+#35748+#20540+#12301+#20998+#32452+#21576+#29616+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#34917+#40784+#26684+#24335+#24555+#25463+#38190+#65306+'Ctrl+K '+#38142+#25509+#12289+'Ctrl+Shift+` '+#34892+#20869+#20195+#30721+#12289+'Ctrl+Shift+5 '+#21024+#38500+#32447+#12289+'Ctrl+Shift+H '+#39640+#20142+#12289+'Ctrl+Shift+'+#21152+#20943+#21495+#19978+#19979+#26631+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#21319+#32423+' CodeWF.Avalonia 12.1.5.8'+#65306+#20462+#22797+#22823+#32434+#38754+#26495+#22312+#22810+#31383+#24555+#36895+#37325+#24314+#19979+#30340+#23481+#22120+#36234+#30028+#23849+#28291+#65307+#28145+#33394+#27169+#24335+#24341+#29992+#22359+#24213+#33394+#21152+#28145+#19968+#26723+#65292+#36793+#30028+#26356+#28165+#26224+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#37325+#21629+#21517+#19982;

Result:=Result+#21478+#23384+#20026+#32479+#19968+#33258+#32472+#23545+#35805+#26694+#65306+#37325+#21629+#21517+#25509+#20837+#25991+#20214+#33756+#21333+#19982+#21491+#38190+#65292+#21478+#23384+#20026+#24323+#29992+#31995+#32479+#36755+#20837+#26694+#65307+#38190+#30424+#28966+#28857+#29615+#20840+#23616+#32479+#19968+#12290+#10+#10+#10+#10+'## V1.21.1.4'+#65288+'2026-11-09'+#65289+#10+#10+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#22823+#32434+#20391+#26639+#25509+#20837+#20849+#20139+#24211+' MarkdownOutlinePanel'+#65292+#19982+' Vox '+#20849+#29992+#21516+#19968+#23454+#29616+#65307+#23637+#24320+#25345+#20037+#21270+#19982+#23548+#33322+#34892+#20026+#19981+#21464+#65292+#21382+#21490+#25240+#21472+#37197+#32622+#32487+#32493+#29983+#25928+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#26368+#36817+#25171+#24320+#25991+#20214+#30340+#24748+#28014+#25552+#31034+#26174+#31034+#23436+#25972+#36335+#24452+#65306+#25552+#31034+#23485+#24230+#20197+#26412+#22320+#20540+#20889+#20837+#21387+#36807+#20027+#39064+#40664+#35748+#65292+#36229+#38271+#33258+#21160+#25240+#34892+#19981+#20877+#34987+#30828+#35009+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21319+#32423;

Result:=Result+' CodeWF.Avalonia 12.1.5.6'+#65306+#22823+#32434+#38754+#26495+#12289+#31456+#33410+#32534+#21495+#19982+#25991+#26412+#32423+#25552+#21462+#65288+#21547+#36864+#21270+#25195+#25551+#65289+#19979+#27785+#20849+#20139+#24211+#65307+#38271+#25991+#26412+#25552+#31034+#12289+#23548+#22270+#36866+#37197+#19982+#40664+#35748+#37197+#33394+' teal '+#21475+#24452+#21516+#27493+#32479+#19968+#12290+#10+#10+#10+#10+'## V1.21.1.3'+#65288+'2026-11-08'+#65289+#10+#10+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#21319+#32423+' CodeWF.Avalonia 12.1.5.4'+#65292+#20462+#22797+#21363+#26102+#32534+#36753+' Ctrl+Enter '+#34987+#25991+#26412+#26694+#40664+#35748+#25442+#34892+#25250+#20808+#22788+#29702+#12289+#30772+#22351+#27573+#33853+#19982+#34892+#20869+#26679+#24335+#30340+#38382+#39064+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#38405+#35835+#19982+#21363+#26102+#32534+#36753+#20013+#30340+#34920+#26684+#26412+#22320+#22270+#29255+#24674+#22797+#27491+#24120+#27979+#37327+#21644+#26174+#31034+#65292+#24182+#34917+#20805+#23454+#38469+#25991+#31456+#21452+#22270+#22238+#24402+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#26631+#39064+#26639+#22806+#35266+#19982+#35821;

Result:=Result+#35328+#22270+#26631+#32553+#23567+' 2px'+#65292+#20445+#30041+#21407+#26377+#28857+#20987+#21306+#22495+#12290+#10+#10+#10+#10+'## V1.21.1.2'+#65288+'2026-11-08'+#65289+#10+#10+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#24120+#35268+#26631+#39064+#33756+#21333+#12289+#32423+#32852+#33756+#21333+#19982+#27491+#25991+#33756+#21333+#21462+#28040+#22266+#23450+#23485+#24230+#65292+#25353+#20869+#23481+#33258+#28982+#27979+#37327+#65292+#20445+#30041+#23631+#24149+#36793+#30028+#32422+#26463+#65307+#22810+#35821+#35328+#26631+#39064+#20445+#25345+#21333+#34892+#26174+#31034+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#22823+#32434+#36873+#20013+#29366+#24577+#19982+#26174+#24335+#23548+#33322+#20998+#31163+#65292+#20462+#22797+#28857+#20987+#24050+#36873+#31456+#33410+#26080+#25928+#21644+#31163+#23631+#26631+#39064+#23450+#20301+#65307+#21516+#21517+#26631+#39064+#25353+#28304+#30721+#34892+#21306+#20998+#65292+#25903+#25345+' Enter / Space '+#37325+#22797+#28608+#27963+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#38405+#35835+#35270+#21475+#21464+#21270+#21516+#27493+#24403+#21069+#31456+#33410+#39640+#20142+#65292+#19981+#21453+#21521+#35302+#21457;

Result:=Result+#36339+#36716+#25110+#25250+#27491+#25991+#28966+#28857+#65307+#29992+#25143+#25805+#20316+#22823+#32434+#26102+#19981+#20027+#21160+#25386+#21160+#21015+#34920+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#26356+#26032+' README'+#12289+#24555+#36895+#24320+#22987+#21644+#25972+#32452+#30495+#23454+#25511+#20214+#25130+#22270+#65292+#22686+#21152+#22235+#35270+#22270+#12289+#22823+#32434+#38405+#35835+#36319+#38543+#21450+#22806+#35266+#20999+#25442+#21160+#22270+#65292+#34917+#40784+#31163+#32447+#25991+#26723+' GIF '+#25171+#21253+#12290+#10+#10+'- '+#9989+'['+#39564+#35777+']-'+#34917+#20805+#33756+#21333+#24067+#23616+#12289+#22823+#32434+#23454+#38469+#28857+#20987+#12289+#37325+#22797+#23548+#33322+#12289+#38405+#35835+#36319+#38543+#21450+' NativeAOT '+#31383+#21475+#22238+#24402+#65292+#20445+#30041+#21487+#31354+#31867+#22411+#19982+' C# '+#39044+#35272+#29305+#24615+#25903+#25345+#12290+#10+#10+#10+#10+'## V1.21.1.1'+#65288+'2026-11-08'+#65289+#10+#10+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21319+#32423+#33258+#30740+#24211+#21644+#20844+#24320+' NuGet '+#20381+#36182+#65292+#21253+#21547+' SkiaSharp'+#12289+'HarfBuzzSharp '+#19982+' PdfPig '+#39044;

Result:=Result+#35272+#29256+#26412+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#34917+#20840+#22810+#26681+#24037+#20316+#21306+#39564+#35777+#22841+#20855+#65292+#20462+#27491+#32534+#36753+#22120+#27169+#26495+#12289+#26174+#31034+#22120+#20449+#24687+#21644+#21487+#36873+#25490+#29256+#38190+#30340+#21487+#31354+#36793+#30028+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#21338+#23458+' YAML '+#22836+#22312+#38405+#35835+#21644+#21363+#26102+#35270+#22270+#26174+#31034+#20026+#20803+#25968+#25454+#21345+#65292+#20998+#31867+#12289+#26631+#31614+#12289+#26085+#26399+#21450+#21407+#22987+#20998+#38548+#31526+#20445+#25345+#23436+#25972+#65307+#20462+#22797+#24377+#23618+#29366+#24577+#39068+#33394+#36164+#28304+#30340+#30011+#21047+#36716+#25442+#24322+#24120+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#39318+#27425+#36816+#34892+#23578+#26080+#33609+#31295+#30446+#24405+#26102+#65292+#28165+#29702+#19981+#23384+#22312+#30340+#33609+#31295+#19981+#20877+#35823+#25253+#20445+#23384+#22833+#36133+#65307+#21407+#29983+#30028+#38754+#38376+#31105+#21516+#26102+#26816+#26597+#25805+#20316+#38169+#35823+#25552+#31034+#12290+#10+#10+'- '+#9989+'['+#39564+#35777+']-';

Result:=Result+#23558+#21487+#31354+#35686+#21578+#20316+#20026+#32534+#35793+#38169+#35823+#65292+#20445+#25345+' C# '+#39044+#35272+#29305+#24615+#25903+#25345+#65307+#26032+#22686+#23454+#38469+' NativeAOT '+#31383+#21475+#12289+#25991+#26723+#19982+#22235+#35821+#26126+#26263+#24067+#23616+#39564+#35777+#65292+#24182+#38548+#31163+#39564+#35777+#37197+#32622+#12290+#10+#10+#10+#10+'## V1.21.0.0'+#65288+'2026-11-05'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26631+#39064+#26639+#12300+#26356+#26032+#12301+#33647+#20024+#65306+#21457+#29616+#26032+#29256+#26412+#24120+#39547+#26631+#39064+#26639+#65292+#38543+#29366+#24577+#21464+#24418+#20026+#19979+#36733+#36827+#24230+#19982+#37325+#21551+#25552+#37266+#65292+#37197+#33394+#20999+#25442+#23454+#26102+#36319+#38543+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26356+#26032+#26085+#24535+#27668+#27873+#65306+#29256+#26412+#12289+#26085+#26399+#12289+'['+#31995+#32479+#35201+#27714+']'+#24341+#29992+#22359+#19982+#26032+#22686+'/'+#20248+#21270+'/'+#20462+#22797+'/'+#21024+#38500+#20998+#32452+#26465+#30446+#19968+#30446+#20102+#28982+#65292+#21487+#30452+#36798+#23436+#25972+#26085+#24535+#25110+#31435;

Result:=Result+#21363+#26356+#26032+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26356+#26032+#31383+#25903+#25345+#26368+#23567+#21270+#65306+#19979+#36733+#36716+#21518+#21488+#32487+#32493+#36827+#34892+#65292+#36827+#24230+#36716+#26631+#39064+#26639+#33647+#20024+#65292+#23436+#25104+#21518+#25552+#37266+#37325+#21551+#23433+#35013+#12290+#10+#10+#10+#10+'## V1.20.2.0'+#65288+'2026-11-03'+#65289+#10+#10+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#30028+#38754+#23494+#24230+#32852+#21160+#20391+#26639+#12289+#23548+#33322+#12289+#24037+#20855+#26465+#12289+#26597+#25214+#26465+#12289+#33756+#21333+#12289+#24377+#23618+#12289+#20559+#22909+#35774+#32622+#21644+#23548+#22270+#24037+#20855+#30340+#25805+#20316+#31354+#38388+#65307+#27491+#24120+#26723+#20445+#30041+#21407+#22411+#22522+#32447+#65292+#27491+#25991+#12289+#28304+#30721+#21450+#25991+#20214+#21015+#34920+#30340+#29420+#31435+#23383+#21495+#35774+#32622+#20445+#25345+#26377+#25928+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#23494+#24230+#20999+#25442+#20351+#29992+' Avalonia '+#21407+#29983+#25209+#37327+#36164+#28304+#26356+#26032+#65292+#19968+#27425+#36890+#30693+#21160+#24577+#32465+#23450+#65292+#36991;

Result:=Result+#20813+#36880+#39033+#20889+#36164+#28304+#24341+#21457+#37325+#22797+#21047+#26032+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#26126+#26263+#27169+#24335+#20351+#29992+#20027+#39064+#23383+#20856+#19982+#21160+#24577+#36164+#28304+#32465+#23450+#65292+#20572+#27490+#37325+#22797+#24212+#29992+#27491+#25991+#25490+#29256+#65307+#20061+#24352+#37197+#33394+#21345+#21644+#21313+#19977+#24352+#25490+#29256+#21345+#22797+#29992+#20869+#23481+#65292+#20999+#25442+#26102+#26356+#26032+#39068+#33394+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#33756+#21333+#19982+#24377+#23618+#37325+#26032+#25171+#24320+#26102+#20351+#29992+#26368+#26032+#23494+#24230+#65307+#26631+#39064+#33756+#21333+#20445+#30041+#29420+#31435+#20869+#36317+#65292+#34920+#22836+#28151+#33394+#19982+#24378+#35843+#33394+#25237+#24433+#33258+#21160+#36319+#38543+#37197+#33394+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#19979+#36733+#26356+#26032+#26102+#36827+#24230+#26465+#19982+#21697+#29260+#12289+#29366+#24577+#25991+#26696+#37325+#21472+#65307+#26816+#26597+#26356+#26032+#21644+#19979+#36733+#24377+#23618+#32479+#19968+#21697+#29260+#26631+#35782+#65292+#24182+#32422+#26463;

Result:=Result+#24377+#31383+#36793+#30028+#12290+#10+#10+'- '+#9989+'['+#39564+#35777+']-'+#26032+#22686+#23494+#24230+#32852+#21160+#12289+#21333+#27425+#36164+#28304+#36890+#30693+#12289+#20027+#39064+#38646+#36164+#28304+#37325+#20889+#12289+#39044+#35272+#21345+#29255+#22797+#29992+#21450+#37197+#33394+#65295+#25490+#29256+#32452+#21512+#22238+#24402+#65292+#24182+#25509+#20837+' GitHub Actions'+#12290+#10+#10+#10+#10+'## V1.20.1.1'+#65288+'2026-11-03'+#65289+#10+#10+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#33258+#30740+#24211+#32479+#19968+#20351+#29992+' CodeWF.Avalonia 12.2.48.1 '+#27491+#24335+' NuGet '+#21253+#65292+#31227+#38500+#20505+#36873+#28304+#30721+#22266+#23450+#37197+#32622+#65307+#20849+#20139+#24211+#27979+#35797+#32479+#19968+#20351+#29992+' xunit.v3'+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-PDF '+#23548+#20837+#20381+#36182+#21319+#32423+#33267+' PdfPig 0.1.17-alpha-202611030024-c46d2'+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20027+#20998+#25903+#21457+#24067+#22522+#20110+' .NET 11 RC '+#19982+' Avalonia 12.1.5'+#65292+#38598+#20013+#31649+#29702+#26694+#26550+#21450+#20381+#36182+#29256+#26412+#12290+#65288+'win7-archive '+#20998+#25903;

Result:=Result+#24050+#38543+' 2026-11-21 '+#20027+#32447+' Win7 '+#20860+#23481+#33853+#22320+#32780+#21024+#38500+#12290+#65289+#10+#10+#10+#10+'## V1.20.1.0'+#65288+'2026-11-02'+#65289+#10+#10+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20998+#21035+#20445+#23384+#26222+#36890+#31383+#21475+#23610+#23544+#19982+#26368+#22823+#21270+#29366+#24577+#65292+#20462+#22797+#21551+#21160+#21518+#25302+#21160+#26631+#39064+#26639+#20173+#20445+#25345+#26368+#22823+#21270+#23610+#23544+#30340+#38382+#39064+#65307+#20860+#23481+#26087+#29256+#35823+#20445+#23384+#30340+#23631+#24149+#23610+#23544+#65292+#26368+#23567+#21270+#21644+#20840+#23631+#20851+#38381+#19981+#20877+#35206+#30422+#26222+#36890+#23610+#23544+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#26631+#39064+#26639+#19979+#26041+#24674+#22797+#21407+#22411+#23436+#25972+#36793+#26694+#39068+#33394+#30340+' 1px '+#20998+#38548+#32447+#65292+#25552+#39640+#27973+#33394+#19982+#28145+#33394+#37197+#33394+#19979+#30340+#28165+#26224+#24230+#12290+#10+#10+#10+#10+'## V1.20.0.0'+#65288+'2026-11-02'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#28436+#31034+#25991+#26723+#22260+#32469+' C#'+#12289+'.NET '+#19982;

Result:=Result+' Avalonia '+#37325+#26032+#32534+#25490+#65292+#34917+#20805+' .NET '+#21382+#21490+#21450+' C#/.NET '+#29256+#26412+#20851+#31995+#65292+#35206+#30422+' Markdown '+#20803+#32032+#19982+' 24 '+#31867+' Mermaid '+#22270+#34920+#65288+#21547+' Venn'+#12289+'TreeView'+#65289+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#28304+#30721+#19982+#21363+#26102+#32534+#36753+#20849+#29992+#24211+#31471+#36873+#21306+#28014+#26465+#21644+#26679+#24335+#38754+#26495+#65292+#26657+#20934+#24748+#28014+#20301+#32622+#12289+#25991+#23383+#22522+#32447+#19982+#22270+#26631+#65292+#20445+#30041+#36873+#21306+#12289+#28966+#28857+#21644+#25764+#38144+#35821+#20041+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#28151+#25490+#23383+#21495+#22312+#25554+#20837+#20809+#26631+#12289+#36873+#25321+#25991+#23383+#26102+#35009+#20999+#21516+#19968+#34892+#23567+#23383+#65292+#20197+#21450+#24425+#33394+#25991+#23383+#36873+#20013+#21518+#21069+#26223+#19981+#21487+#35835+#30340+#38382+#39064+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#38405+#35835+#21644+#21363+#26102+#32534+#36753+#20013+#21333+#20987+' Mermaid '+#21363+#21487+#32534+#36753+#22270+#34920+#19978+#26041+#30340;

Result:=Result+#29420+#31435+#28304+#30721+#21345+#29255+#65292+#28857+#20987+#27491+#25991+#33258+#21160+#25552+#20132+#24182+#25910+#36215+#65292+#36830+#32493+#20999+#25442+#22270+#34920+#20445+#30041+#20462+#25913+#65292+#38405+#35835+#20301+#32622+#19981+#36339+#22238+#25991+#39318+#65307+#31227+#38500+#39069+#22806+#32534+#36753+#20837+#21475+#19982+#25805+#20316+#25552+#31034+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21333+#38405+#35835+#27491+#25991+#26368+#22823+#23485+#24230+#38543+#24403+#21069+#26174+#31034+#22120+#25193+#23637+#33267+#23631+#23485+#30340+#19968+#21322+#65292+#32467+#21512+' DPI '+#19982+#20869+#23481+#32553+#25918+#25442+#31639+#65292+#31364+#31383+#33258+#21160+#25910+#32553+#65307+#32452+#21512+#24067+#23616+#20445+#25345+#21407+#26377+#38405+#35835+#26639+#35268+#26684+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#33609+#31295+#24674+#22797+#21306+#20998+#24322+#24120+#36864+#20986+#19982+#27491+#24120+#20851+#38381+#65306+#27491+#24120+#20445+#23384+#25110+#25918+#24323+#21518+#28165+#29702+#26412+#20250+#35805+#33609+#31295+#65292+#21462+#28040+#20851+#38381+#32487+#32493+#20445+#30041+#32534+#36753+#65307+#24322+#24120+#36864+#20986;

Result:=Result+#30340+#33609+#31295+#20173+#21487+#39044+#35272+#24674+#22797+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#24674+#22797+#25991+#20214+#21015+#34920+#19982+#26641+#24418+#35270+#22270+#30340+' Markdown '+#31867+#22411+#22270+#26631+#65292+#24182+#21516+#27493+#27983+#35272+#22120+#21407+#22411+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#26657+#20934+#20391+#26639+#20851+#38381+#29366+#24577+#12289+#26631+#39064+#26639+#26410+#20445+#23384+#26631+#35760+#12289+#25490+#29256+#21246+#36873+#12289+#28369+#22359+#12289+#20559+#22909+#24377+#23618+#38452+#24433+#19982+#21363+#26102+#34920+#26684+#22278+#35282+#65292+#34917+#20805+#21491+#38190+#33756+#21333+#40736+#26631+#12289+#28378+#36718+#19982+#38190+#30424+#22238+#24402+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20845+#20010+#33258+#30740+#24211+#20381+#36182+#32479+#19968+#21319+#32423+#33267+' CodeWF.Avalonia 12.2.48 '+#27491+#24335+' NuGet '+#21253+#65292+#31227+#38500+#20505+#36873+#28304+#30721+#22266+#23450+#37197+#32622+#65292+#27491+#24335+#26500+#24314+#30452+#25509+#20174+#20844+#20849+#28304+#36824+#21407+#12290+#10+#10+#10+#10+'## V1.19.0.0'+#65288+'2026-11-02'+#65289+#10+#10+#10+#10;

Result:=Result+'- '+#10024+'['+#26032+#22686+']-'+#34920+#26684+#19982+#22270+#29255+#25509+#20837+#33258+#30740+#24211+#20844+#24320+#27169+#22411+#65306+#34920+#26684+#24037+#20855+#30452+#25509+#28040+#36153+' MarkdownTableData/MarkdownTableBlock'+#12289+#22270+#29255+#36208+#24211+#31471+#33258+#36866+#24212+#23610+#23544+#31574+#30053+#65292+#36864+#24441+' LayoutUpdated '+#25195+#25551+#25511+#20214+#26641+#30340+#20020+#26102+#23454+#29616+#65307+#34920+#26684+#39044+#35272+#33258+#36866+#24212+#31383+#21475+#65292+#26087+#24037+#20855+#26465+#27531+#30041+#28165+#29702+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#21363+#26102+#32534+#36753+#33756+#21333+#20197+' AXAML + ViewModel '+#37325+#26500+#65306+#22797+#29992+#24211+#31471+' Semi '+#26631+#20934+#33756+#21333+#39033+#27169+#26495+#65292+#21629+#20196+#30001+' MarkdownElementMenuViewModel '+#25552+#20379+#65292+#19978+#19979+#25991+#28304+#30721+#34892+#30001+#24211+#32465+#23450+#20379+#32473+#65307+#28304+#30721+#22797+#21046+#25913+#22768+#26126+#24335+#21629+#20196+#24182+#21024+#38500+#37325+#22797+#24555+#25463+#38190+#22788+#29702+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#36873+#21306+#28014;

Result:=Result+#26465+#36319+#38543+#25991+#23383+#31471+#28857+#65306+#36328+#27573+#36873+#21306+#31471+#28857+#31934+#30830+#21270+#65292+#21453+#21521+#36873+#21306+#12289+#28378+#21160+#19982+#24067+#23616+#20999+#25442+#36319+#38543+#22238+#24402+#35206+#30422+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#28436+#31034+#25991+#26723+#19971+#31687+#37325+#20889+#65306+#20197+' C# '+#19982+' Avalonia '+#20026+#20027+#32447+#30340+#25216+#26415+#25991+#31456+#37197+' SVG '+#25554+#22270+#65292+#20869+#23481+#21462+#33258+#24494+#36719+#23448+#26041+#25991+#26723+#19982+' Avalonia '+#23448+#32593+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#22823+#32434+#35206+#30422+#24067+#23616+#25353+#21407+#22411+#33853+#20301+#65306+'800px '+#31383+#21475+#22823+#32434+' 344px'+#12289+#22235+#36793+' 8px'+#65292+#20391+#26639+#22270+#26631+#32479+#19968+#30011+#24067+#19982+#36873+#20013+#21069+#26223+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#22806+#35266+#19982+#25490+#29256+#20840+#38754+#23545+#40784+#21407+#22411+#23454+#27979+#65306+#37197+#33394+#21345+#29255+#31526+#21495+#19982+#24748+#20572+#21069+#26223+#12289+#21313+#19977+#31181+#25490+#29256+#39044+#35272;

Result:=Result+#30340+#23383+#20307+#24341+#29992+#19982+#35013+#39280+#12289+#24037+#20316+#21488+#25490+#29256+#21345+#29255+#12289+#20195+#30721+#22359+#22278+#35282+#19982+#20869+#36317+#36880+#39033+#26657+#20934+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20559+#22909+#35774+#32622+#25171+#30952+#65306+#28369+#22359+#23454+#24515+#28369+#38062+#19982+#36712+#36947+#12289+#31383+#21475+'/'+#21160+#25928+#20998+#31867+#25991+#26696+#12289+#31383+#20869+#23545+#35805+#26694+#21435+#37325+#22797+#22806+#26694+#19982+#22806+#23618+#38452+#24433+#12289+#28966+#28857+#29615+#20122+#20687+#32032+#21462+#26679+#20462+#27491+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#33756+#21333+#38190+#30424+#35821+#20041+#19982+#35270+#35273+#31934+#20462+#65306+#21491+#38190+#33756+#21333+#20122+#20687+#32032+#28322+#20986+#20462+#22797+#12289+#26631+#39064+#33756+#21333+#36880+#39033+#21462+#25972+#32047+#35745+#20559+#31227+#28040+#38500+#12289+#26684+#24335+#28322+#20986+#33756+#21333+#25991+#23383+#24067+#23616+#12289+#33756+#21333+#38190+#30424+#23548+#33322+#19982+#36755+#20837+#39034+#24207+#22238+#24402+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#38271+#25991+#26723;

Result:=Result+#23436+#25972+#28378+#21160+#19982+#20843+#31181+#24067+#23616+#20999+#25442+#24615+#33021+#27979+#37327+#20837+#22238+#24402+#65288+#23454+#27979+#25968+#25454+#35760+#24405+#65292+#38750+#36798+#26631+#22768+#26126+#65289+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#28304+#30721+#35270+#22270+#25991+#26411+#22359+#25805+#20316+#36234+#30028+#65292+#35206+#30422+' LF/CRLF '+#215+' '+#26377+#26080+#23614+#25442+#34892+#30340+#27573+#33853+#19982+#34920+#26684+#22238+#24402+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#23548+#22270+#39044+#35272+#24573+#30053+#26126+#26263+#20027+#39064+#20998+#25903+#33394+#34920+#65307+#22270+#34920+#28304+#30721+#23637+#24320+#19982+#34394+#25311+#21270+#21518+#30340+#28857+#20987+#23450+#20301+#20462+#22797+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#23548+#33322+#25991+#23383+#33258+#28982+#34892+#39640+#24674+#22797+#65292+#26085+#35821+#30701+#26631+#31614+#19981+#20877+#25442+#34892+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-NuGet '+#26412+#22320+#28304+#31227+#20986+#20179+#24211+#26681+#27835+' CI '+#36824+#21407+' NU1301'+#65288+#26356+#26032+#27969+#31243+#22238+#24402+#22810+#26085+#32418+#30340;

Result:=Result+#30495+#22240+#65289+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20381+#36182+#21319+#32423+#33258+#30740+#24211+' 12.2.46 '+#19982+' Toolkit 1.1.2 '+#27491+#24335+#21253+#65288+#34920+#26684+#24037+#20855+#27169+#22411+#12289+#21363+#26102+#33756+#21333+#25250+#21344+#20462+#22797+#12289+#28304+#30721+#34892+#21495+#22522+#32447+#23545+#40784+#12289+#23548+#22270+#20845+#22806+#35266+#31561+' 34 '+#39033+#24211+#31471+#20462+#35746+#38543+#29256+#36827+#20837+#65289+#12290+#10+#10+#10+#10+'## V1.18.1.0'+#65288+'2026-10-30'+#65289+#10+#10+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#29366+#24577+#26639+#32553+#25918+#22366+#25913+#32534+#35793+#32465+#23450+#65292+#28040+#38500+' 8 '+#26465+' AOT '+#35009+#21098+#21578+#35686+#65288+'win-x64 '+#26366+#34987+#38646+#22238+#24402+#38376+#31105+#25318+#19979+#65289+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#38754+#26495+#38388+#36317+#23545+#40784+#21407+#22411+#40784+#24179+#25340+#36148+#65306+'4px '+#38388+#38553+#36864+#24441+#20026+' 1px '+#21457+#19997+#32541+#65292+#38754+#26495+#30452+#35282+#12289+#26080+#25551+#36793+#25237+#24433+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#38124+#38754;

Result:=Result+#37197+#33394+#24402+#20301+#65306+#26631+#39064+#26639+'/'+#24038+#26609+'/'+#20391+#26639+'/'+#22823+#32434+'/'+#31383+#26684+#22836+#36208+' Surface '+#20196+#29260+#19982+#32440+#38754+#25289+#24320+#26723+#20301+#65292+#36890+#30693+#26465+#22522+#24231+#19982+#32553+#25918+#22366+#21516+#27493+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#21407+#22411+#19977+#35270+#22270+#34917+' vertical '+#20998+#38548+#26041+#21521+#65292+#28210+#26579+#19982+#26641+#35821+#20041+#19968+#33268+#65288+#32463+#30830+#35748+#20197+#23454+#29616+#30340+#20004+#34892+#32467+#26500+#20026+#20934+#65289+#12290+#10+#10+#10+#10+'## V1.18.0.0'+#65288+'2026-10-30'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26631+#31614+#34892+#36801+#39030+#26639+#65306+#19977+#35270+#22270+#39029+#31614+#65288+#22270+#26631+' + '+#25991+#23383+#65292+#27963+#21160+#39033+#27491+#25991+#33394+#21152+' 2px '+#24213+#37096+#30701+#32447+#65289+#19982+#21491+#20391+#32534+#36753+#27169+#24335+#19979+#25289+#25353+#21407+#22411+#33853+#21040+#26631+#39064+#26639+#19979+#26041+#19968+#34892+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25991+#20214+#21015+#34920+#20116+#38190;

Result:=Result+#25490+#24207+#33756+#21333+#65306+#20114+#26021+#21333+#36873+#12289+#36873+#20013+#39033+#24378+#35843+#36719+#24213+#65292+#24377+#23618+#35268+#26684+#23545+#40784+#21407+#22411+' .files-sort-menu'+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#25552+#31034+#28014+#23618+#37197+#33394+#25353+#21407+#22411+#32431+#21453+#36716+#65306+#28145+#33394+#25552+#31034+#20026+#22696+#24213+#32440+#23383+#65292+#38543+#26126+#26263+#19982+#37197+#33394+#32763+#36716+#65292+#20462+#22797+#26263+#33394+#19979+#40657+#23383+#19981+#21487+#35835+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#38405+#35835+'/'+#23548+#22270+#32553+#25918+#22366+#25910+#36827+#29366+#24577+#26639+#32553+#25918+#27133+#65288+#21407+#22411+' .statusbar-zoom'+#65289+#65292+#31383+#26684+#20869+#24748+#28014+#22366+#36864+#24441+#65292+#36824+#21407+#38062+#20998+#21035+#37325+#32622+#27491+#25991+#32553+#25918+#19982+#36866+#24212+#30011+#24067+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#22806+#35266+#33756+#21333+#33394+#21345+#21246+#36873+#31227+#33267+#21345+#29255+#21491+#19979+#35282+#65292+#19982+#21407+#22411+' ::after '+#20301+#32622+#19968+#33268+#12290+#10+#10+'- '+#128027+'[';

Result:=Result+#20462+#22797+']-'+#32452+#21512+#24067+#23616+#39044+#35272+#36793+#36317+#25353+#21407+#22411+#20998+#26723+#65288+#21333+#31383+#26684+' 30/52/88'+#12289+#32452+#21512+' 24/32/56'+#65289+#65292+#19981+#20877+#20849+#29992+#21516+#20540+#12290+#10+#10+#10+#10+'## V1.17.0.0'+#65288+'2026-10-30'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#28304+#30721+#35270+#22270+#24403+#21069+#34892+#20004+#20214+#22871+#65306+#33394+#26465+#22443+#24213+#12289+#34892+#21495+#21015+#24378+#35843+#21152+#31895+#65292+#34892+#39640+#19982+#34892+#21495+#38543+#20889+#23383+#21495+#26723+#65288+'13/15/17 '+#215+' 1.75'+#65289+#21516+#27493+#20280+#32553+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#28304+#30721+#35270+#22270+#35821+#27861+#31526+#21495+#38477+#35843+#65306+#20117+#21495+#12289+#22260+#26639+#12289+#24378+#35843+#23450+#30028+#31526+#12289+#38142+#25509+#25324+#21495+#12289+#21015+#34920+#19982+#34920+#26684+#35760+#21495+#32479+#19968+#28784+#35843+#65292+#26631+#39064+'/'+#24341+#29992+'/'+#20195+#30721+'/'+#38142+#25509+#25353+#35821+#20041+#33394+#65292+'"'+#31526+#21495+#36864+#21518+#12289+#20869+#23481+#21521+#21069+'"'+#65288+#33258+#30740;

Result:=Result+#24211+' 12.2.31'+#65289+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25171+#23383+#26426+#27169+#24335+#20809+#26631+#34892+#36319+#38543+#65306+#24320+#21551+#21518+#20809+#26631+#34892+#20445+#25345+#35270+#21475+#22402+#30452+#23621+#20013+#65292+#37197+#21512+#28378+#21160+#36234+#36807+#25991+#26723+#23614+#65288+#33258+#30740+#24211+' 12.2.31'+#65289+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#23548+#22270+#30011+#24067+#25302+#25341+#20809+#26631+#25913+#25235+#25163+'/'+#25569+#25331+#65292+#24120+#24577+#19982+#25302+#21160+#20013+#24418+#24577+#38543+#21407+#22411+#65288+#33258+#30740+#24211+' 12.2.31'+#65289+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#31383+#21475+#32423+#23548+#33322+#26639+#65288+#25991+#20214+'/'+#22823+#32434+'/'+#25628+#32034+'/'+#35774+#32622+#65289+#21462+#20195+#22359+#35282+#25240+#21472+#38062+#65307+#37325+#21629+#21517+#23545+#35805+#26694+#25509+#20837+#32479+#19968+#28966+#28857+#37197+#26041+#24182+#34917+#36335+#24452+#22359+#38754+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26597+#25214+#26465+#34917+#27491+#21017+#12289+#21306+#20998+#22823+#23567+#20889+#12289+#25972+#35789+#21305+#37197;

Result:=Result+#24320+#20851+#19982+#12300+#19978+#19968+#20010+#12301+#25353+#38062+#65307+#25991+#20214+#21015+#34920+#25913+' Typora '+#24335+#21333+#34892+#24418+#24577+#24182+#24102+#20116+#38190+#25490+#24207+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#30028+#38754+#39592+#26550+#31934+#20462+#19968+#36718+#65306+#26631+#39064+#26639+#21435+#37325+#20837+#21475+#25442+#32431+#22270+#26631+#12289+#20391+#26639+#34917+#38754+#26495+#22836+#24182+#32479+#19968+#20004+#26639+#21475+#24452+#12289+#29366+#24577+#26639+#25913+' 28px '+#36890+#26639+#21344+#20301+#34892+#12289+#31383+#26684+#22836+' 36px '+#26631+#31614+#34892+#12289+#20840+#23616+#28378+#21160+#26465+' 9px '+#36879+#26126+#36712+#36947+' 5px '+#20869+#32553+#28369+#22359+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20132+#20114+#24577+#34917+#40784+#65306+#36755+#20837+#26063+#25353+#21407+#22411+#20998+#26723+#34917+#28966+#28857+#29615+#12289+#38190+#30424+#28966+#28857+' 2px '+#24378+#35843+#22806+#29615+#12289+#20027+#25353+#38062+#20809+#26197+#19982+#22270+#26631+#24748+#20572+'/'+#25353+#21387+#24577+#12289+#33756+#21333+#38190+#30424+#23548+#33322+#35821+#20041+#12290+#10+#10+'- '+#9889+'['+#20248;

Result:=Result+#21270+']-'+#38405+#35835+#19982+#32534+#36753+#20869+#36793+#36317+#36880+#36793+#23545+#40784+#21407+#22411+#23454+#27979+#20540+#65292+#28145+#33394+#20027+#39064+#36873+#20013+#25991+#26412+#24674+#22797+#21487+#35835+#65288+#36873+#21306+#24213+#38543+#20061+#37197+#33394+#27966+#29983+#65289+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#36890+#30693+#26465+#21361+#38505+#24577+#65306+#23384+#38169+'/'+#23548+#20986+#38169+'/'+#33609+#31295+#38169+'/'+#35835+#38169+#22235+#31867+#36716+#21361+#38505+#37197+#33394+#24182+#21319+#32423+#35835+#23631+' alert'+#65292+#24674+#22797+#33609+#31295+#19982+#22806+#37096+#29256+#26412+#20445+#25345+#20013+#24615+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#25991+#20214+#31354+#24577+#25913+#24378+#35843+#33394+#22278+#28857+#27178+#25490+#65292+#21152+#36733+#22833+#36133+#37325+#35797+#25913+#24378+#35843+#33394+#25991+#23383+#38062+#65307+#23548+#22270+#24037+#20855+#34892+#21333+#34892+#27178+#28378+#25509+#31649+#31364+#31383+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#24050+#21024+#38500+#25490+#29256+#38190+#19981+#20877+#23548+#33268+#21551+#21160+#23849+#28291+#65292+#22238+#36864+#31616+#32422;

Result:=Result+#25490+#29256+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#23548+#22270+#26679+#24335+#24377+#23618+#21387+#30011+#24067+#26102+#35270+#21475+#36991+#35753+#19982+#31934+#30830+#36824+#21407+#12289+#27493+#39588+#26631+#31614+#31354+#25552+#31034+#24320+#23631+#23849+#28291+#12289+#26356+#26032+#26085+#24535+#21306+#29420+#31435+#28378+#21160+#25353+#38062+#38025+#24213+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#28304+#30721+#32534+#36753+#21306+#23383+#21495+#38543+#25490+#29256+#26723+#21518+#34892+#39640+#26410+#36319+#30340+#38169+#20301+#65307+#38271+#20195+#30721+#27178+#21521+#28378+#21160+#26465+#25302+#21160+#19981+#20877+#35823+#25913+#25991+#26723+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20381+#36182+#21319+#32423+' CodeWF.Avalonia 12.2.31'+#65306+#38271+#20195+#30721+#20998+#22359+#25490+#29256+#12289+#36873+#21306+#20540+#22352+#26631+#12289+#22359+#29366+#24577+#23384+#20648+#12289+#26631+#39064+' HeadingLevel '+#26080+#38556+#30861+#12289+'ToolTipHelper'+#12289+#20195+#30721+#22359+#24037+#20855+#26465+#19982+#26412+#22320+#21270+#21047+#26032+#20462+#22797+#12290+#10+#10+#10+#10+'## V1.16.0.0'+#65288+'2026-10-29'+#65289+#10;

Result:=Result+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#27491+#25991+#25490+#29256+#19982+#23548+#22270+#26679+#24335+#24377+#23618+#25913+#20026+#12300+#36873+#20013+#21363+#25910+#12301+#65306+#24212+#29992+#21518+#31245+#20505+#33258+#21160+#25910+#36215+#35753+#20986+#30011+#24067+#30475+#25928+#26524+#65292+#23548+#22270+#35302+#21457+#38062+#22238+#26174+#12300+#32467+#26500+' '+#183+' '+#39118+#26684+#12301+#24403+#21069+#32452+#21512+#65292+#25910+#36215+#21518+#19981+#24517+#37325+#24320+#24377+#23618+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26597+#25214+#26465+#34917+#27491+#21017+#12289+#21306+#20998+#22823+#23567+#20889+#12289+#25972+#35789+#21305+#37197+#19977+#20010+#24320+#20851+#65292+#21407+#22411+#19982+#23454+#29616+#21516+#27493+#33853+#22320+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#32548+#32439+#23548+#22270+#20998+#25903+#33394+#25509+#20837+#22270+#34920+' series '+#20843+#33394+#26495+#65306+#26126+#26263+#20004+#22871+#19982+' Mermaid '+#22270+#21516+#28304+#21516+#26063+#65292+#35299+#20915+#32548+#32439+#26723+#25972+#20307+#20559+#32032+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#19987+#19994+#21270+#25490+#29256+#22522;

Result:=Result+#32447+#65306+#21322+#20687+#32032+#23383+#21495+#28165+#38646+#12289+#23383+#37325+#25910+#25947+' 400/600/700 '+#19977+#26723+#12289+#25511+#20214+#39640+#24230+#24402+' 4pt '+#32593+#26684+#24182+#19982+#23383+#27573+#26723+#32479+#19968+#65288+#33258+#30740+#24211+' 12.2.26 '+#21516+#39057+#65289+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#24418+#29366+#35821+#35328+#32426+#24459+#65306+#20840+#31449+#35064+#20889+#33014+#22218+#22278+#35282+#24402+#20837+' pill '+#20196+#29260+#38543+#12300+#30028+#38754+#22278+#35282+#12301+#32553+#25918+#65307+#22270+#26631+#32479+#19968+' 1.7 '+#32447+#23485+#12289+#23567+#22270+#26631+#25353+#27604+#20363+#36731+#25551+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#36974+#32617+#27966+#29983+#38454+#26799+#65306+#23545+#35805+#26694+#19982+#24341+#23548+#36974+#32617+#24213+#33394+#27987+#24230+#38543+#20027+#39064+#36208+#65292+#26263+#33394+#26356+#28145+#26356+#27785+#65292+#20462+#22797+#21333+#20540+#36974+#32617+#26263+#33394+#20559+#27973+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#40664+#35748+#37197+#33394+#20174+#38747+#34013+#25913+#20026+#38738+#30887+#65292+#19982+#21697+#29260+#26631+#35782;

Result:=Result+#32511+#21516+#26063+#65307+#24050+#36873+#20854+#20182+#37197+#33394+#30340+#29992+#25143+#19981+#21463+#24433+#21709+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20559+#22909+#35774+#32622+#35266+#24863+#19971+#22788+#23545+#40784+#21407+#22411+#65306+#36164+#28304+#30446+#24405+#36755+#20837+#26694+#22238+#24402+#27491+#24120+#26041+#35282+#12289+#12300+#20165+#30417+#21548+' 127.0.0.1'+#12301+#24038+#23545+#40784+#12289+'MCP '+#25511+#20214+#19982+#23458+#25143+#31471+#25353+#38062+#21435+#33014+#22218+#21270+#12289+#19979+#25289+#31661+#22836+#25910+#25947+#33267+' 12'+#215+'12 '+#24182+#19982+#25991+#23383+#22402+#30452+#23621+#20013+#12289+#22806+#35266+#34920+#21333+#34892+#39640+#25910+#32039+#12289+#23548+#22270+#24037+#20855+#26465+#25991+#23383+#21435+#21152+#31895+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#23548+#22270+#26679+#24335+#24377+#23618+#21387+#20303+#30011+#24067+#26102+#35270+#21475+#33258+#21160+#36991+#35753+#12289+#20851+#38381+#31934+#30830+#36824+#21407+#65292+#36873+#23436+#32467+#26500+#19981+#20877+#34987+#24377+#23618+#25377+#20303+#39044+#35272+#12290+#10+#10+#10+#10+'## V1.15.1.0'+#65288+'2026-10-28'+#65289+#10+#10;

Result:=Result+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25991+#20214+#26641+#20197+#24037+#20316+#21306+#20026+#26681+#24182+#25509+#20837+#25991+#20214+#31867+#22411+#22270+#26631+#65292+#30446+#24405+#25913+#25353+#38656+#21152+#36733+#65292+#26032+#22686+#30446+#24405+#26381+#21153+#23618+#19982+#32531+#23384+#30417+#25511+#65292+#22823+#30446+#24405+#23637+#24320+#19981+#20877+#19968+#27425+#24615+#38138+#28385+#20840+#26641+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#20803+#32032+#33756+#21333+#34917+#40784+#21407+#22411+#12300+#25991+#23383+#26684+#24335+#12301+#12300+#25554+#20837+#12301+#23376+#33756+#21333+#65292+#20116+#39033+#34892+#20869+#21160+#20316+#39318+#27425+#21487+#36798+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26597+#25214+#26465+#34917+#12300+#19978+#19968+#20010+#12301+#25353+#38062+#65292+#21160+#20316+#19982+#24320+#20851+#24230+#37327+#25353+#21407+#22411+#20998+#26723+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#23548+#22270+#26679+#24335+#24377+#23618+#25913+#20026+#32467+#26500+#12289+#39118+#26684+#20004+#25490+#21516+#23631+#65292+#39118+#26684+#21345+#34917+#35828+#26126+#25991+#26696+#65292+#36873+#23436+#32467+#26500;

Result:=Result+#21363+#28857+#20142+#19979+#19968+#25490+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-MCP '+#25805+#20316+#23457+#35745+#34920+#25913+#29992+' CodeWF.Avalonia.DataGrid'+#65292+#20960+#20309+#21387+#22238+#21407+#22411+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26816+#26597+#26356+#26032+#23545+#35805+#26694+#30340+#26356+#26032+#26085+#24535+#25353+#21407+#22411+#31867+#22411+#21270+#65306+#20998+#33410+#34920+#22836+#21152+#22235+#26723+#35821+#20041+#33014+#22218+#65292+#25442+#19978+#21697+#29260+' Logo'+#65292+#25991+#26696+#25913+#20026+#12300+#26032+#29256+#26469+#20102+' + '+#24403+#21069+#29256+#26412+#12301+#65292+#26085+#24535+#31227+#21040+#25353+#38062+#19978+#26041+#24182+#24120+#39547+#23637+#24320+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#38405+#35835+#32553+#25918+#25913+#20026+#25972+#31687+#24067+#23616+#32553+#25918+#65292+#26368+#22823+#26723+#19981+#20877+#25130+#26029+#27573+#33853+#19982+#22270+#34920+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-Toast '+#25552+#31034+#25353+#21407+#22411+#33853+#21040+#31383+#21475+#24213+#37096+#65292+#38271+#25991+#26696+#33258+#21160+#25442+#34892+#24182+#23621+#20013+#12290+#10+#10;

Result:=Result+'- '+#9889+'['+#20248+#21270+']-'+#31364+#31383+#21475+#36827+#19977+#35270+#22270+#26102+#33258+#21160+#25910+#36215+#25991+#20214+#23548+#33322+#65292+#24182+#25552+#31034+#22914+#20309+#20877+#25171+#24320+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#33258+#23450+#20041+#20027+#39064+#32534+#36753+#24377+#23618+#34917+' H2 '+#35013+#39280+#26723+#20301+#65292+#22235+#26723+#29031+#21407+#22411+#33853+#21040+#28210+#26579+#36164+#28304+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20381+#36182+#21319+#32423+' CodeWF.Avalonia 12.2.24'+#65306+'Markdown'+#12289+'Lite'+#12289+'Lang '+#21516+#27493+#21319+#21253+#65292+#21551+#21160+#26102+#20195+#30721+#39640+#20142+#39044+#28909+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#36864+#20986+#28436+#31034+#19981+#20877+#29992+#28436+#31034+#20960+#20309+#30340+#37319+#26679+#35206+#30422+#20840+#25991+#38170+#28857+#65292+#38271+#25991+#26723+#38405+#35835+#20301+#32622+#20934+#30830+#22238+#21040+#36864+#20986+#21069+#30340+#31456+#33410+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#22270+#34920+#25968+#25454+#33394+#26495+#19982+#22635+#20805+#33394+#26495+#21516+#21462+#21407+#22411+' series ';

Result:=Result+#20196+#29260+#65307+#37197+#33394+#29983+#25104+#22120+#30011+#24067+#19977+#38190+#25913+#35835+#21435+#33394+#28201+#21518+#30340+#27966+#29983+#20540+#65292+#26263+#33394+#30011+#24067+#19981+#20877+#25972+#20307+#20559+#34013+#20559+#26837+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#23548+#20986+#25490+#29256+#26597+#34920+#36208+' Resolver'+#65292+#23610+#23544+#26723+#25353+#19977+#26723+#35821+#20041+#21028+#23450+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#33258+#23450+#20041+#37197+#33394+#19982+#25490+#29256+#28014+#23618+#22235+#35821+#25991+#26696+#25910+#21475+#65292+#20462+#27491+' HEX '+#22238+#20889+#19982+#26657+#39564+#12290+#10+#10+#10+#10+'## V1.13.0'+#65288+'2026-10-27'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#33258+#21160+#20445+#23384+#24320+#21551+#26102+#20197+#30913+#30424+#20026+#21807+#19968+#30495+#20540+#65306+#22806+#37096+#31243+#24207+#20462+#25913+#24403+#21069+#25991+#20214+#38745+#40664+#33258+#21160+#36733+#20837+#65292+#36733+#20837+#21069+#20869+#23481+#21487+#25764+#38144+#25214+#22238+#65292+#20840+#31243+#19981+#20877+#20986+#29616+#12300+#26816+#27979+#21040+#22806+#37096+#29256+#26412+' ';

Result:=Result+#183+' '+#35831+#20808+#27604+#36739+#12301+#31867+#38459+#26029+#25552+#31034+#65307+#20572+#27490+#36755+#20837+#30340+#38450+#25238+#31383+#21475+#20869+#36824+#26377+#26410+#33853+#30424+#38190+#20837+#26102+#21516+#26679+#38745+#40664+#36733+#20837+#65292+#24182+#20197+' toast '+#21578+#30693+#26410+#20445+#23384+#30340+#20462+#25913+#24050+#38543+#36733+#20837+#20002+#24323+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#20559+#22909+#35774+#32622+#22806+#35266+#20998+#21306+#26032+#22686+#12300+#30028+#38754+#21160+#25928+#12301+#19982+#12300+#30028+#38754+#22278+#35282+#12301+#19977+#26723+#20998+#27573+#25511+#20214+#65292+#20999+#25442+#21363+#26102+#29983+#25928+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20381+#36182+#21319+#32423+' CodeWF.Avalonia 12.2.18'+#65306+#27969+#24335+#26032+#22359+#28129+#20837+#12289+#24555+#29031+#24046+#20998+#22686+#37327+#21047+#26032+#65292+'AOT '+#35009+#21098+#21578+#35686+#38376+#31105+#20840+#37327+#25910+#25947+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20840+#37096+#20998+#27573+#25511+#20214+#25910+#36827+#24211+#20869+#20849+#20139+' SegmentedPanel'+#65306+#36712+#36947+#12289+#25351+#31034+#22359;

Result:=Result+#12289+#24377+#23618+#28014+#36215+#24213+#33394+#19982+#25490+#29256+#24377+#23618+#24230+#37327+#36880+#39033+#23545+#40784+#21407+#22411+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#38405+#35835+#25490+#29256+#24377+#23618+#20108+#27425+#28857+#20987+#21487+#25910+#36215+#65307+#23548+#22270+#26679+#24335+#24377+#23618+#32467+#26500+#19982+#37197+#33394+#23545+#40784+#21407+#22411+#65307+#28436+#31034+#24213+#37096+#36827+#24230+#26465+#25353+#30495+#23454+#24378+#35843+#33394+#28210+#26579+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#23433+#35013+#21253+#32500+#25252+#39029+#19981+#20877+#37325+#22797+#32599+#21015+#23433+#35013+#20301+#32622+#12289+#23637+#24320+#24577+#19981+#30041+#31354+#20449+#24687+#21345+#65292+#20869+#23884+#26356+#26032+#26085+#24535+#19982+#25991+#26723+#36880+#23383+#21516+#27493+#65307+#23433+#35013+#33050+#26412+#34892+#23614+#24402+#19968+#21270+#12290+#10+#10+#10+#10+'## V1.12.0'+#65288+'2026-10-27'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#38405+#35835+#19982+#23548+#22270+#35270+#22270+#21152+#24748+#28014+#32553+#25918+#22366+#65306+#19982+#28436+#31034+#27169+#24335+#20849+#29992+#21516+#19968;

Result:=Result+#26522+#32431+#25302+#21160+#26465+#25511+#20214+#65292+#21435+#25481+' A'+#8722+'/A+ '+#19982+#24120+#39547+#30334+#20998+#27604+#65292+#30334+#20998+#27604+#21482+#22312+#25302+#21160+#26102+#20197+#27668+#27873+#28014+#22312+#28369+#22359+#19978+#26041+#65292+#28378+#36718+#19982+#24179+#31227+#25913+#30340+#20493+#29575+#19968+#24182+#22238+#20889+#25302+#21160+#26465+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#24213+#37096+#24748+#28014+#20214+#20849+#36724+#65306+#24038+#21491+#25240+#21472+#38062+#12289+#23621+#20013+#12300+#38405+#35835+' / '+#23548+#22270+#12301+#33014+#22218+#12289+#21491+#19979+#35282+#32553+#25918+#22366+#30340+#20013+#24515+#32447+#20005+#26684+#20849+#32447+#65292+#20301+#32622+#19982+#31383+#21475+#23494+#24230+#26080+#20851+#65307+#28436+#31034+#27169+#24335+#21516+#27493+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#32553+#25918+#36328+#20250+#35805+#25345+#20037+#21270+#65306+#20869+#23481+#32553+#25918+#65288+'50'+#8211+'200%'+#65289+#12289+#23548+#22270+#20493+#29575+#65288+'1'+#8211+'200%'+#65289+#12289+#28436+#31034+#20493+#29575+#65288+'100'+#8211+'250%'+#65289+#21508+#20889+#21508+#30340+#38190+#65292+#25913+#19968;

Result:=Result+#22788+#19981+#21160+#20854+#20313+#65292+#20889+#30424+#21518+#25442+#26032+#23454+#20363+#37325+#35835+#39564+#35777+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#28436+#31034+' `+ / -` '+#36880+#26723+#35843+#20493+#29575+#12289+#36824+#21407+#25353+#38062+#22238+#21040+#36827+#20837+#26102+#30340+#22823+#23567+#65307+#28436+#31034+#26631+#39064+#26639+#21482+#26174+#25991+#20214+#21517+#65292+#19982+#21407+#22411+#19968+#33268+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#28436+#31034+#35270+#22270+#26415+#35821+#22235+#35821+#32479+#19968+#20026+#12300+#38405+#35835+' / '+#23548+#22270+#12301+#65307+#28436+#31034+' chrome'+#65288+#26631+#39064+#26639+#39640+#24230+#12289+#20998+#27573+#33014+#22218+#12289+#22823+#32434+#25240+#21472+#25163+#26564+#65289+#36880+#39033+#23545+#40784+#21407+#22411+#65292+#21313+#22330+#26223+#36880+#20687+#32032+#23545+#29031+#22797+#26680+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20381+#36182+#21319+#32423+' CodeWF.Avalonia 12.2.13'+#65306+#38405+#35835+#38170+#28857+' Save/Restore '+#25353+#22359+#24207+#21495+#19982+#22359+#20869+#27604+#20363+#23450+#20301+#12289+#23548+#22270+#32553+#25918+#37327+#31243+#25913;

Result:=Result+#30001+#23487+#20027+' MinZoom/MaxZoom '+#25484+#25569+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#36864+#20986+#28436+#31034+#21518+#38271+#25991+#26723+#38405+#35835+#20301+#32622+#20572+#22312+#20559+#31227+#30340+#31456+#33410+#65306+#33853+#38170+#21518+#31561+#24067+#23616+#25910+#23614+#20877+#22797+#39564+#22359+#24207+#21495+#65292+#20559+#31227+#26410+#25910+#25947+#21017+#37325+#26032+#23450+#20301+#65292+#38271+#25991+#31163+#23631+#22359+#20445+#25345+#34394+#25311+#21270+#12290+#10+#10+#10+#10+'## V1.11.0'+#65288+'2026-10-25'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#21457+#24067+#26032+#22686+#21508+#24179+#21488+#32511+#33394+#29256+#21387+#32553+#21253+#65306+'Windows '+#19982+' macOS '+#20026+' zip'+#12289+'Linux '+#20026+' tar.gz'+#65292+#19982+#23545+#24212+#23433+#35013+#21253+#20986+#33258+#21516+#19968+#20221+#20135+#29289+#24182+#38468+#21508+#33258+#30340+' SHA-256 '+#26657+#39564+#25991+#20214+#65292+#19981+#24819+#23433+#35013+#30340+#29992+#25143+#35299+#21387+#21363+#29992+#65307+'Release '+#36164+#20135+#22240+#27492+#20174+#20116+#21253+#20116+#26657+#39564+#25193+#20026+#21313+#21253+#21313+#26657+#39564+#12290;

Result:=Result+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#23433+#35013+#21253+#32500+#25252+#39029+#25353+#21407+#22411+#37325+#25490+#65306+#24050+#23433+#35013+#34892+#21482+#25253+#26412+#26426+#29256+#26412+#19982+#23433+#35013+#26085+#26399+#65292+#31532+#20108+#34892+#25913+#20026+#20107+#23454+#38472+#36848+#12300+#23433+#35013+#21253+' <'+#29256+#26412+#21495+'>'+#12301+#24182+#22312+#21491+#20391+#26631+#27880+#21457+#24067+#26085+#26399+#12289+#38468+#19978+#12300+#26597+#30475+#26356+#26032+#26085+#24535+#12301+#24378+#35843+#20837+#21475+#8212+#8212+#28857+#20987+#21518+#31383+#21475+#21152+#23485+#65292+#21491+#26639+#23637+#24320+#38543+#21253+#30340+#36825+#20221+#26356+#26032+#26085+#24535+#65292+#40664+#35748+#21482+#23637+#24320+#26368+#26032+#19968+#33410+#65292+#26356+#26089+#29256+#26412+#21487+#25240+#21472+#26597+#30475+#65307+#12300+#25171+#24320+#12301+#24443+#24213+#31227+#38500+#65292+#21491+#19979+#35282+#21807+#19968+#19968+#39063+#25191+#34892+#25353+#38062+#36319+#38543+#23433+#35013+#35814+#24773+#37324+#30340+#21333+#36873+#22312+#12300+#21319+#32423+' / '+#20462+#22797+#23433+#35013+' / '+#21368+#36733+#12301+#20043+#38388+#20999+#25442+#65288;

Result:=Result+#21368+#36733+#38477+#20026+#25991+#23383+#25353+#38062+#65289+#65292+#25972+#39029+#24378+#35843+#33394+#38543+#20043+#33853+#22312+#25152+#36873+#25805+#20316+#19978+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#32500+#25252+#39029+#30340+#26356+#26032+#26085+#24535+#26639+#20999+#22351+#20013+#25991+#26465+#30446+#8212+#8212+'Inno '+#30340+' Pos '+#25226+#38750+' ASCII '+#23383+#31526+#25353+#20004+#20010+#21333+#20803+#35745+#25968+#65292+#32780+#21462+#23376+#20018+#25353+#19968+#20010+#23383+#31526+#35745+#65292+#26085+#26399+#25324+#21495+#19982+#26631+#31614+#21518+#30340+#36830+#23383+#31526+#22240+#27492+#33853+#22312+#38169+#20301+#19978+#65307+#25913+#29992+#36880+#23383+#31526+#23450+#20301+#65292+#21457+#24067+#26085+#26399+#19982+#12300+'['+#26032+#22686+'] '+#27491+#25991+#12301+#30340+#20999+#20998+#24674+#22797+#24178+#20928+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#30452+#25509+#25171+#24320+#31243+#24207+#26102+#19981+#20877+#33258+#21160+#36733+#20837+#38543+#21253+#30340+#20845+#20221+#28436+#31034+#25991+#26723+#8212+#8212+#26410+#24102+#21442+#25968+#30340+#21551+#21160+#21482+#30041+#19968+#20221+#31354+#30333+#25991+#26723;

Result:=Result+#65292+#25991+#20214+#21015+#34920+#30001+#29992+#25143+#33258+#24049+#25171+#24320+#20915+#23450+#65307+#28436+#31034+#25991+#26723+#20173+#21487+#20174+#12300+#25991+#20214+' '+#8594+' '+#28436+#31034+#25991+#26723+#12301+#25171+#24320+#65292+#24037+#20316+#21306+#24674+#22797+#24320+#20851+#30340+#34892+#20026+#19981+#21464+#12290+#10+#10+#10+#10+'## V1.10.0'+#65288+'2026-10-25'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#31383+#21475+#25913+#25104+#22359+#29366+#24067+#23616+#65306+#26631+#39064+#26639+#30333+#24213+#12289+#27491+#25991+#21306+#28784+#30011+#24067+#65292+#25991+#20214+#26639+#12289+#32534+#36753+#35270+#22270+#12289+#22823+#32434+#21508+#33258+#25104+#20026+#22278+#35282+#25551+#36793+#22359+#65292+#36793+#32536+#30041+' 10px'+#12289+#22359+#38388+#30041+' 4px'+#65292+#30028+#38754+#23618+#32423+#19968+#30524+#21487+#36776+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#24213+#37096+#29366+#24577+#26639+#36864+#24441+#65292+#25913+#20026+#24748+#28014+#22312+#27491+#25991+#19979+#26041+#30340+#22278+#35282+#33014+#22218+#65306+#20013+#38388+#26159+#12300+#28304+#30721+' / '+#38405+#35835+' / '+#23548+#22270+' / '+#21363+#26102;

Result:=Result+#12301+#20998+#27573+#30452+#36873+#65292+#21491+#31471+#26174+#31034+#23383+#25968+#65307+#24067+#23616+#30011+#24266+#22312+#33014+#22218+#27491+#19978+#26041+#25171+#24320+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25991+#20214+#19982+#22823+#32434+#30340+#25240+#21472+#25353+#38062+#31227+#21040+#22359+#35282+#65288+#23637+#24320+#26102+#36148+#22359+#20869+#19979+#35282+#12289+#25240+#21472+#26102+#36148+#31383+#36793+#65289+#65292+#20301+#32622+#38543+#31383+#21475+#23485+#24230+#23454+#26102+#36319+#38543+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#35270+#22270+#20998+#26639+#21487+#25302+#25341+#65306+#28304+#30721+#65295+#39044+#35272+#65295+#23548+#22270+#20043+#38388+#19982+#19978+#19979+#20998+#26639+#37117+#33021+#25302+#21160+#65292+#27604+#20363+#25353+#24067+#23616+#20998+#21035+#35760+#20303+#65292+#38190+#30424+#21487+#29992+#26041+#21521+#38190+' 5% '+#24494+#35843+#12289+'Home/End '+#25758+#36793+#30028+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#12300+#24037+#20855+#12301+#33756+#21333+#24182+#20837+#12300+#25991+#20214+#12301+#65306+#20559+#22909+#35774+#32622+#12289+#23383+#25968+#32479+#35745+#12289+#24179+#21488+#22797;

Result:=Result+#21046+#12289+'MCP '+#30452+#25509+#22312+#25991+#20214+#33756+#21333+#23637+#24320+#65292+#39030+#32423+#33756+#21333+#30001+#19971+#20010+#20943+#20026+#20845+#20010+#65307+#35270+#22270+#33756+#21333+#21435+#25481+#19982+#24213+#37096+#33014+#22218+#37325+#22797+#30340+#24320+#20851+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#27491+#25991+#25490+#29256+#24377+#23618+#25913+#20026+' 4 '+#21015+' 3 '+#34892+#21345+#29255+#65292+#39044+#35272+#21435+#25481+#22810+#20313+#26631+#35760+#65292+#35828+#26126+#19982+#24341+#29992+#21508+#21344+#22266+#23450+#34892+#25968+#65292+#19977+#31181+#30028+#38754+#23494+#24230+#19979+#37117+#26080+#38656+#28378+#21160+#21363+#21487+#30475+#21040+#12300+#26032+#22686+#25490+#29256+#12301+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26597+#25214+#26465+#29420+#31435+#25104+#22359+#65292+#19982+#35270+#22270+#22359+#21516+#23485+#65307+#25991+#20214+#21015+#34920+#30340+#25490+#24207+#12289+#21047+#26032+#12289+#25240+#21472+#24555+#25463+#38062+#31227+#21040+#25628+#32034+#26694+#27491+#19979+#26041+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#20803+#32032+#33756+#21333+#21452+#20837+#21475+#19982+#34920+#26684;

Result:=Result+#32467+#26500+#24341+#25806+#65306+'20 '+#39033+#34920+#26684+#32467+#26500+#25805+#20316+#12289+#27573+#33853+#36716+#25442+#12289+#22359+#30340+#25554+#20837+#21024+#38500+#12289+#20219+#21153+#21246+#36873+#20999+#25442+#19982+#31896+#36148+#20026+#32431+#25991+#26412+#65292+#25805+#20316+#21518+#20809+#26631+#22238+#21040+#21407+#21333+#20803+#26684+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#26631+#39064+#26639+#31383+#21475+#25511+#21046+#25913+#29992+#38543+#24102+#30340+' Lucide '+#30690+#37327+#22270+#26631+#65292+#22823+#32434+#25910+#36215+#38062+#34917+#24748+#20572+#21453+#39304+#19982+#26080+#38556+#30861+#21517+#31216+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20381+#36182+#21319+#32423+' CodeWF.Avalonia 12.2.9'+#65306+#25490+#29256+#30446+#24405+#31561+#27604+#32553+#25918+#12289+#23548+#22270+#21345+#29255+#21407+#22411+#21270+#12289+#25972+#31383+#28014+#23618+#27133+#65307+'Mermaid '+#22270+#34920+#37197+#33394+#19982+#23494+#24230+#32852+#21160+#23545+#40784+#21407+#22411+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#30028+#38754+#23494+#24230+#19977+#26723+#65288+#32039+#20945+' / '+#27491+#24120+' / '+#23485+#26494+#65289+#36827;

Result:=Result+#20837+#20559+#22909+#19982+#22806+#35266+#33756+#21333+#65307+#37197+#33394+#21345+#34917+#22806+#25193+#24378+#35843+#29615+#65292+#24377+#20986+#23618+#31661+#22836+#32479+#19968+#24182+#35302+#21457+#25991+#23383+#22402+#30452+#23621+#20013+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21491+#20391+#36741+#21161+#26639+#25910+#25947+#20026+#21333+#19968+#22823+#32434+#38754+#26495+#65292+#25991+#31456+#20449+#24687+#25913+#30001+#23646+#24615+#23545+#35805+#26694+#25215+#36733+#65292+#31456+#33410+#35814+#24773+#24748+#28014+#22238+#21040+#23548+#22270+#21491+#19978+#35282+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#38405+#35835+#31383+#26684+#39064+#27880+#25353+#21407+#22411+#37325+#25490+#65288+#39064+#27880+#23621+#24038+#12289+#25490+#29256+#20837+#21475+#23621+#20013+#12289+#38025+#20303+#38062+#23621+#21491+#65289+#65292+#34920+#26684+#24037+#20855+#19982+#39044+#35272+#33410+#22863+#23545+#40784+#21407+#22411+#23454+#27979+#23610+#23544+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#25490+#29256+#30011+#24266+#37325+#20889+#65306+#27599+#24352+#21345+#29255+#29420+#31435+#39044+#35272+#12289+#26041+#21521+#38190+#27983+#35272+#65292+#36873;

Result:=Result+#25321+#21518+#19981+#20877+#20851+#38381+#38754+#26495+#65307+#23548+#22270+#26679+#24335+#24377+#23618+#25913+' 3 '+#21015+#32593+#26684+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#36864+#20986+#19982+#20999+#25442+#25991+#26723+#30340+#26410+#20445+#23384+#25552+#31034+#25353+#31995+#32479+#20445+#23384+#26694+#37325+#32472+#65288+#20445+#23384+' + '+#20002+#24323+' / '+#21462+#28040+#65289+#65292+#20854+#20313+#24377+#23618+#23485+#24230+#32479+#19968+#25910+#25947+#21040+' 480'+#12289+'620 '+#20004+#26723+#65292+#24377+#23618+#32972+#26223+#32479+#19968+#20026+#30333+#33394+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20559+#22909+#35774+#32622+#25353+#21407+#22411+#20998+#20845+#31867+#65306+#32534+#36753+#22120+#39029+#31934+#31616+#12289+#36164+#28304+#30446+#24405+#19982+#21069+#26223+#33394+#24102+#36873+#25321+#22120+#12289+#23548+#20986+#39029+#25913+#39029+#36793+#36317+#25302+#25341+#12289+'MCP '+#23458+#25143+#31471+#19982+#23457+#35745+#25913+#20998+#27573+#39029+#31614+#24182+#34917+#27979+#35797+#36830+#25509+#19982+' stdio '+#26725+#25509+#65292+#23457+#35745+#25913+#19977+#21015+#20498+#24207+#34920+#26684+#12290+#10+#10+'- '+#128027;

Result:=Result+'['+#20462+#22797+']-'+#36864+#20986+#28436+#31034+#21518+#38405+#35835+#35270+#22270+#21482+#21097+#24403+#21069+#31456+#33410+#27491+#25991+#8212+#8212+#29616+#22312+#36864+#20986+#30636+#38388+#26080+#26465+#20214+#22238+#33853+#20840+#25991+#65292+#21518+#32493+#20219+#20309+#26174+#38706+#37117+#28210+#26579+#25972+#31687+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-Native AOT '+#29256+#26412+#21551+#21160+#21363+#22240+' libSkiaSharp '+#23849+#28291+#8212+#8212+#23548+#22270+#28857+#38453+#25913+#29992+#20301+#22270+#36148+#29255+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#26597+#25214+#26367+#25442+#26465+#21491+#20391+#34987+#35009+#25481+#65292+#35745+#25968+#24509+#31456+#12289+'Aa'+#12289+#20840+#23383+#21305+#37197+#19982+#20851+#38381+#38062+#24674+#22797+#23436+#25972+#21487+#35265+#65307+#23548+#22270+#26679+#24335+#24377+#23618+#37325+#26032+#21487+#25171+#24320+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#26356+#26032+#26085+#24535+#19982+#40483+#35874+#31383+#20307+#22312+#21333+#23454+#20363+#36716+#21457+#26102+#36328+#32447+#31243+#23849+#28291+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20999+#25442+#25991+#26723;

Result:=Result+#21518+#27491+#25991+#28378+#21160+#20301+#32622+#19981+#22797+#20301+#12289+#30028+#38754+#23494+#24230+#19982+#25490+#29256+#25913+#21160+#21482+#22312+#21551+#21160+#26102+#29983+#25928+#31561+#38382+#39064+#12290+#10+#10+#10+#10+'## V1.9.0'+#65288+'2026-10-22'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#29366+#24577+#26639+#20013+#22830+#26032+#22686+#12300+#28304+#30721+' / '+#38405+#35835+' / '+#23548+#22270+#12301+#19977+#27573+#30452+#36873+#65292+#12300+#26356+#22810+#12301+#25171+#24320+#23436+#25972+#24067+#23616+#30011+#24266+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#28304+#30721+#12289+#38405+#35835+#12289+#23548+#22270+#19977+#22788+#24037+#20855+#26465+#21487+#12300+#38025+#20303+#12301+#65306+#40664+#35748+#38025+#20303+#24120+#39547+#65292+#21462+#28040+#21518+#24748+#28014+#33258+#21160+#38544+#34255+#65292+#29366+#24577+#20250+#34987+#35760+#20303+#65307+#26032+#25163+#24341+#23548+#26399+#38388+#33258+#21160+#20840+#31243+#38025+#20303+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#28436+#31034+#23383+#21495+#25913+#20026+' A'+#8722+' / '+#25302+#21160+#26465+' / A+ '+#21152+#30334+#20998+#27604+#35835+#25968+#65292;

Result:=Result+'1.0'+#8211+'2.5 '+#23454+#26102+#32553+#25918+#27491+#25991+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26032+#25163+#24341+#23548+#65306+#31532+' 3 '+#24149+#30495+#23454+#23637+#24320+#12300+#22806+#35266+#12301+#38754+#26495+#25552+#31034+#23494+#24230+#19982+#37197+#33394+#65307+#31532+' 4 '+#24149+#31561+#22270+#34920+#30495+#27491+#20986+#22270+#20877+#32487+#32493+#65307+#31532+' 5 '+#24149+#25913+#29992+#36731+#25552+#31034+#65307+#24341+#23548+#21345+#25442+#25104+#28857+#29366+#36827+#24230+#19982+#19978+#19968+#27493+'/'+#32487+#32493+'/'+#19979+#19968+#27493+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25991+#26723+#27700+#21360+#25903+#25345+#23383+#21495+#12289+#21069+#26223+#33394+#12289+#31895+#32454+#19982+#23454+#26102+#26679+#20363+#65292+#38405+#35835+' / '+#21363+#26102+' / '+#28436+#31034+' / '+#23548+#20986+#19968+#33268+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#30028+#38754+#37197+#33394+#25903+#25345+#26032+#22686+' / '+#32534+#36753+' / '+#21024+#38500+#29992+#25143+#37197+#33394+#65288+#21452+#26126+#26263+' 4 '+#33394+#65292+#20854+#20313+#35821+#20041+#38190+#33258+#21160+#27966+#29983+#65289+#12290+#10+#10+'- ';

Result:=Result+#10024+'['+#26032+#22686+']-'+#23548+#22270+#25903+#25345+#20845+#31181+#24067+#23616+#65288+#21333+#20391+#26641+#24418+' / '+#21452+#20391+#24179+#34913+' / '+#20013+#24515+#25918+#23556+' / '+#21521+#19979+#26641+#24418+' / '+#30446+#24405+#26641+' / '+#40060+#39592+#22270+#65289+#19982+#20845+#31181+#26679+#24335+#65288+#28165+#38597+' / '+#32548+#32439+' / '+#32447+#26694+' / '+#33014+#22218+' / '+#33033+#32476+' / '+#40657+#30333+#65289+#65292+#38543+#35774+#32622+#25345+#20037+#21270+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#38405+#35835+#35270+#22270+#34920+#26684+#24748+#20572+#20986+#29616+#12300+#22797+#21046+' Markdown / '+#19979+#36733+' CSV / '+#39044+#35272+#34920+#26684+#12301+#65307+#22270+#34920+#25903+#25345+#21452+#20987+#36827+#20837+#28304+#30721+#32534+#36753+#19982+#23454+#26102+#39044+#35272+#65292+#20445+#23384+#21487+#25764+#38144+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25490+#29256+#30011+#24266+#25903+#25345+#26032+#22686+' / '+#21024+#38500+#33258+#23450+#20041+#25490+#29256+#65288+#22522+#20110+#31616+#32422+#27966+#29983+#65292+#20379+#28210+#26579+#19982+#23548+#20986+#20351+#29992+#65289+#12290+#10+#10+'- '+#10024;

Result:=Result+'['+#26032+#22686+']-'+#25991+#20214+#33756+#21333+#25903+#25345+#20174+' HTML / Word / PDF '+#23548+#20837+#20026+#26410+#20445+#23384+#25991+#26723+#65292+#24182+#26032+#22686+#12300+#20445+#23384+#20840+#37096+#12301+#20837+#21475+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#21333+#23454+#20363+#36816+#34892+#65306+#20877+#27425+#25171+#24320+#25991+#20214+#20250+#36716+#21040+#24050+#24320+#31383+#21475+#65292+#19981+#20877+#37325+#22797+#24320+#36827+#31243+#65307+#25991+#26723+#20445+#23384+#36880+#36335+#24452+#20889+#20837+#38145+#12290+#10+#10+'- '+#128296+'['+#20248+#21270+']-'+#20559+#22909+#35774+#32622+#21435+#25481+#12300+#35774+#32622+#24050+#20445+#23384+' / '+#23436+#25104+#12301+#39029+#33050+#65292+#25913+#20540+#21363+#29983+#25928+#65307+#22806+#35266+#39029+#38598+#20013+#21160+#25928+#19982+#27700+#21360+#21442+#25968+#12290+#10+#10+'- '+#128296+'['+#20248+#21270+']-'+#29366+#24577+#26639+#23383+#25968+#20837+#21475+#25913+#20026+#25171+#24320+#25991+#31456+#32479+#35745+#28014+#23618+#65307+#38405+#35835+#19982+#21363+#26102+#34920+#26684+#38138+#28385+#27491+#25991+#23485+#24230+#12290+#10+#10+#10+#10+'## V1.8.0'+#65288+'2026-10-22';

Result:=Result+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26631+#39064+#26639+#26032+#22686+#12300+#22806+#35266+#12301+#33756+#21333+#65306+#27973+#33394+#12289+#28145+#33394+#12289+#36319+#38543+#31995+#32479+#19977+#26723+#26126+#26263+#19982+#31934+#36873+#37197+#33394+#21363+#28857+#21363+#25442+#65292+#36873+#25321+#20250+#34987+#35760+#20303+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#30028+#38754+#37197+#33394+#25509+#20837+#20849+#20139+#37197+#33394+#27880+#20876+#34920+#65292+#19982+' CodeWF '+#32452+#20214+#24211+#20849+#29992+#21516+#19968+#22871+#21697+#29260+#37197+#33394+#65292+#26126+#26263+#27169+#24335+#19979+#30340+#25991+#23383+#23545+#27604+#24230+#26356+#31283+#23450+#12290+#10+#10+'## V1.7.3'+#65288+'2026-10-21'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#20174+#8220+#25991+#20214+' / '+#28436+#31034+#25991+#26723+#8221+#25171+#24320+#38543+#31243+#24207+#38468+#24102+#30340+#20889+#20316+#12289+#22270+#25991+#12289+#20844+#24335+#21644+#22270+#34920+#26679+#20363+#65292+#31163+#32447+#20063+#33021+#38405+#35835+#21644+#32451+#20064+#12290+#65288+'v1.7.2'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25552+#20379;

Result:=Result+#29420+#31435+#30340+' Windows '+#23433+#35013+#21253+#21046+#20316+#33050+#26412+#65292+#26041+#20415+#20462+#25913+#20195+#30721+#21518+#33258+#34892+#21046+#20316+#23433+#35013+#21253+#12290+#65288+'v1.7.1'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#23433+#35013+#36827+#24230+#26465+#24179+#28369+#21069+#36827+#65292+#20943+#23569+#38378+#30333+#21644+#21345+#39039+#65307+#20851+#38381+#31995+#32479+#21160+#30011+#21518+#30452+#25509+#26174+#31034+#23454+#38469+#36827+#24230+#12290+#65288+'v1.7.2'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#37325+#26032+#25972+#29702+#26356+#26032+#26085+#24535+#65292+#25353+#26085+#26399+#38598+#20013+#23637+#31034+#65292+#29992+#26356+#26131+#25026+#30340+#25991+#23383+#35828+#26126+#21464+#21270+#12290+#65288+'v1.7.2'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#23448+#32593+#20837+#21475+#32479+#19968+#20351+#29992+' vex.codewf.com'+#65292+#24110+#21161+#33756+#21333+#12289+#20851+#20110+#31383+#21475+#21644+#23433+#35013+#39029+#38754+#37117+#21487+#35775+#38382+#12290+#65288+'v1.7.2'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#26356+#26032+#26085+#24535+#12289+#40483+#35874+#22312+#29420+#31435+#31383;

Result:=Result+#21475+#25171+#24320+#65292+#25903+#25345+#20687+#26222+#36890+#25991+#26723+#19968+#26679+#32534+#36753+#65292+#19981+#25171+#26029+#24403+#21069+#20889+#20316+#12290+#65288+'v1.7.2'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21152+#24555+#22270+#34920+#36739+#22810+#30340+#25991+#26723+#20999+#25442+#65292+#20248+#20808+#26174+#31034+#27491+#22312+#38405+#35835+#30340+#22270+#34920+#65307+#22270+#34920+#38543+#39029+#38754+#23485+#24230+#23436+#25972+#32553+#25918+#65292+#19981+#20877+#20986+#29616+#20869+#37096+#28378+#21160+#26465+#12290+#65288+'v1.7.2'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#22270+#34920+#37319+#29992+#27973+#32043+#33410+#28857+#19982+#26580+#21644+#30340+#22810+#33394+#37197+#33394+#65292+#39292+#22270+#12289+#26102+#38388+#32447+#21644+#26705+#22522+#22270+#26356+#26131+#21306+#20998+#65292+#28145+#33394+#27169+#24335+#20063+#33021+#28165+#26970+#38405+#35835+#12290+#65288+'v1.7.2'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#35843+#25972+#39030+#37096+#33756+#21333+#12289+#22806+#35266+#21644+#35821+#35328+#36873+#25321+#12289+#25490+#29256+#19982+#35270+#22270+#38754+#26495+#65292+#20197+#21450+#20559+#22909+#35774;

Result:=Result+#32622+#12289+#20851+#20110+#21644+#26356+#26032+#31383+#21475+#30340+#24067+#23616+#12290+#65288+'v1.7.1'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#33756+#21333+#21644+#24377+#20986+#38754+#26495+#30340+#20986+#29616+#26356+#33258+#28982+#65292+#20851+#38381+#21160+#25928+#21518+#31435+#21363+#21709+#24212+#25805+#20316+#12290+#65288+'v1.7.1'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#32479+#19968+#25991+#20214+#21306+#12289+#25991+#26723+#32467+#26500+#21644+#36741+#21161+#38754+#26495+#65292+#25552+#20379+' 16 '+#22871+#37197+#33394+#19982+' 27 '+#22871+#27491+#25991+#25490+#29256+#12290+#65288+'v1.7.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#35760+#20303+#25991+#20214+#22841+#21644+#25991+#26723+#32467+#26500+#30340+#25240+#21472+#29366+#24577+#12289+#38754+#26495+#23485+#24230+#12289+#25490+#24207+#19982+#39029+#31614+#65292+#25628+#32034+#32467+#26463+#21518+#24674+#22797+#21407+#26469+#30340+#23637+#24320+#29366+#24577+#12290+#65288+'v1.7.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20445+#23384+#12289+#23548+#20986+#21644+#33609+#31295+#24674+#22797+#22833+#36133+#26102+#20445+#30041+#25552+#31034+#65292+#25903+#25345+#37325;

Result:=Result+#35797+#65307+#22806+#37096+#20462+#25913+#21644+#36864+#20986+#21069+#26356+#28165+#26970+#22320+#20445+#25252+#26410+#20445+#23384+#20869+#23481+#12290+#65288+'v1.7.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#32479+#19968+#21508+#24179+#21488+#30340+#32511+#33394+#21697+#29260+#22270+#26631+#21644+#23433+#35013+#30028+#38754+#65292+#25552+#20379+' Windows'+#12289+'Linux '+#21644+' macOS '+#23433+#35013+#21253+#12290+#65288+'v1.7.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#26705+#22522+#22270+#20004+#20391+#30340+#25991+#23383+#21644+#25968+#23383+#23436+#25972+#26174+#31034+#65292+#36739+#38271+#30340+#26631+#31614+#20063+#19981+#20250+#34987+#36793+#32536+#35009+#25481+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#23433+#35013+#21253+#27491+#30830+#26174+#31034+#30005+#33041+#19978+#24050+#23433+#35013+#30340+#29256+#26412+#65292+#19981+#20877+#25226+#23427+#26174+#31034+#25104+#23433+#35013+#21253+#30340+#26032+#29256+#26412+#12290+#65288+'v1.7.2'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#34917+#40784+#23433+#35013+#31383+#21475+#21491+#19978+#35282+#30340+#36793+#26694+#65292+#25913+#21892+#8220+#25171+#24320+#8221+#31561;

Result:=Result+#25353+#38062+#22278+#35282+#30340+#38191+#40831+#12290+#65288+'v1.7.2'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#28436+#31034+#20013+#26469+#22238+#20999+#25442+#31456+#33410+#33021+#21450+#26102+#26356+#26032+#20869+#23481+#65292+#36864+#20986+#28436+#31034+#21518+#20934+#30830+#22238+#21040+#38271+#25991+#26723+#21407+#26469+#30340+#38405+#35835+#20301+#32622+#12290+#65288+'v1.7.2'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20462+#27491+#20999+#25442+#35821+#35328+#26102+#30340+#24322+#24120+#65292+#20197+#21450+#38271+#25991+#26723+#36864+#20986+#28436+#31034+#21518+#38405+#35835+#20301+#32622+#20559+#31227+#30340+#38382+#39064+#12290+#65288+'v1.7.0'+#65289+#10+#10+#10+#10+'## V1.6.5'+#65288+'2026-10-20'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#34917+#40784+#19971+#32452+#26700+#38754+#33756+#21333+#65292+#20197+#21450+#33050+#27880+#12289+#19978+#19979+#26631+#12289+#39640+#20142+#21644+#22810+#31181+#22270+#34920+#27169+#26495+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#20559+#22909+#35774+#32622+#38598+#20013+#31649+#29702+#24037+#20316+#21306+#24674+#22797+#12289+#33258+#21160+#20445+#23384+#12289+#33609+#31295;

Result:=Result+#12289+#23383+#20307+#12289+#22270+#29255+#12289+#27700+#21360+#21644+#23548+#20986+#36873+#39033+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#33258+#21160+#20445+#23384+#20445+#30041+#25991+#20214+#21407+#26377+#32534+#30721+#65292+#24182+#26816+#26597+#22806+#37096+#20462+#25913+#65307+#21516+#21517+#22270+#29255+#20869+#23481+#19981+#21516+#26102+#20998+#21035+#20445+#23384+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-PDF '+#23548+#20986+#25903+#25345+#36873+#25321+#32440+#24352+#12289+#39029+#36793+#36317+#21644+#25991+#23383+#27700+#21360+#65292+#23548+#20986+#21518+#21487+#23450+#20301+#25991+#20214+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-MCP '+#35774+#32622+#20998+#20026+#26381+#21153+#12289+#23458+#25143+#31471+#37197+#32622+#21644+#25805+#20316+#23457+#35745+#19977+#20010+#39029+#31614+#65292+#36830+#25509+#20449+#24687+#26356+#28165+#26970+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-Windows '+#23433+#35013+#31383+#21475+#40664+#35748+#20445+#25345+#31616+#27905+#65292+#21487+#25353+#38656+#23637+#24320+#23433+#35013+#36873+#39033+#21644+#24050+#26377+#23433+#35013+#35814+#24773+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20462;

Result:=Result+#27491+#20445+#23384+#20559+#22909+#21518+#37096+#20998+#32534+#30721+#12289+#25442+#34892+#36873+#39033+#21464+#31354+#30340+#38382+#39064+#12290+#10+#10+#10+#10+'## V1.6.4'+#65288+'2026-10-19'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25991+#20214+#23548+#33322+#19982+#25991+#26723+#32467+#26500+#20998+#21035+#25918+#22312+#24038+#21491+#20004+#20391+#65292+#35760+#20303+#25991+#26723+#32467+#26500+#30340+#26174+#31034+#21644+#24067+#23616+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#34917+#40784+#25991+#20214+#25490+#24207+#12289+#25240+#21472+#19982+#25991+#20214+#22841+#21491+#38190+#25805+#20316+#65292+#25913+#21892+#25991+#26723+#26174+#31034+#21644+#24037+#20316+#21306+#20351+#29992+#20307+#39564+#12290+#10+#10+#10+#10+'## V1.6.3'+#65288+'2026-10-17'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#27491+#25991+#21644+#23548+#22270+#25903+#25345+#28436+#31034+#65292+#25353+' F6 '+#36827+#20837+#65307+#36864+#20986+#21518+#24674+#22797+#21407+#24067+#23616+#21644+#38405+#35835+#20301+#32622+#12290+#65288+'v1.6.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-Windows '+#40664+#35748+#23433+#35013+#21040+#24403+#21069+#29992;

Result:=Result+#25143+#30446+#24405+#65307+#21319+#32423+#26087+#29256+#26102+#20445+#30041+#35774+#32622+#65292+#36801+#31227+#21462+#28040+#25110+#22833+#36133+#21518+#20572+#27490+#23433+#35013+#65292+#36991+#20813+#37325+#22797+#23433+#35013+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#38405+#35835+#12289+#21363+#26102+#32534+#36753+#21644+#28436+#31034+#20013+#30340+#22270+#29255+#38543+#27491+#25991+#23485+#24230+#32553+#25918+#65292+#34920+#26684+#33258+#21160+#20998+#37197+#21015+#23485+#65292+#27973+#28145+#33394+#19979+#26356+#26131+#38405+#35835+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#24110+#21161+#33756+#21333+#21644+#20851+#20110+#31383+#21475+#20849+#29992+#26816+#26597+#26356+#26032+#20837+#21475+#65292+#20851+#38381+#21518+#20877+#27425+#25171+#24320+#21487+#32487+#32493+#19979+#36733+#25110+#23433+#35013+#12290+#65288+'v1.6.1'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#32593+#39029+#34920+#26684+#21487+#30452+#25509+#38405+#35835+#65292+#20445+#30041+#21333+#20803+#26684+#20869+#30340+#25442+#34892+#12289+#21015+#34920+#21644+#25991+#23383+#26684+#24335+#12290+#65288+'v1.6.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#32479+#19968;

Result:=Result+#20013+#25991+#23383+#20307+#12289+#26631+#39064+#34892+#36317+#12289+#27491+#25991+#30041+#30333+#21644+#24037+#20855+#26639+#22270+#26631+#65292+#32431+#38405+#35835+#26102+#38544+#34255+#32534+#36753+#25805+#20316+#12290+#65288+'v1.6.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#25913+#21892+#23433+#35013+#31383+#21475+#22312+#27973+#33394+#26700+#38754+#19978+#30340+#36793+#26694+#12289+#38452+#24433+#21644+#25353+#38062+#26174+#31034+#12290+#65288+'v1.6.2'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20462+#27491+#37096+#20998+' Windows '+#23433+#35013+#21253+#26080+#27861+#25171+#24320+#30340+#38382+#39064+#12290+#65288+'v1.6.1'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#26356+#26032+#23433+#35013+#22833+#36133+#12289+#36229+#26102+#25110+#21462+#28040+#26102+#20445+#30041+#27491+#22312+#36816+#34892+#30340+' Vex'+#65292+#25903+#25345+#37325+#35797+#21644+#26597+#30475+#23433+#35013+#25991+#20214+#12290+#65288+'v1.6.1'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20462+#27491+#38271+#25991+#26723+#36864+#20986+#28436+#31034+#21518+#36339+#21040+#20854+#20182+#31456+#33410+#65292+#20197+#21450+#28857+#20987+#25991+#26723+#32467;

Result:=Result+#26500+#21518+#30446+#26631+#26410+#36827+#20837+#21487+#35265+#21306+#22495+#30340+#38382+#39064+#12290+#65288+'v1.6.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#25913+#21892+#21363+#26102+#32534+#36753+#30340+#36328+#27573+#36873+#25321+#12289+#22797+#21046+#19982+#26367+#25442+#65292+#20197+#21450+#25302+#21160+#26356+#26032+#26085+#24535+#28378+#21160+#26465+#26102+#30340+#21345+#39039+#12290+#65288+'v1.6.0'+#65289+#10+#10+'- '+#10060+'['+#21024+#38500+']-'+#21457+#24067+#19979+#36733+#20013+#31227+#38500+#20415+#25658+' ZIP'+#65292+#32479+#19968+#25552+#20379+#21508+#24179+#21488+#23433+#35013+#21253+#12290+#65288+'v1.6.0'+#65289+#10+#10+#10+#10+'## V1.5.9'+#65288+'2026-10-16'+#65289+#10+#10+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#25554+#20837+#33756+#21333+#30452+#25509+#21015+#20986+#24120+#29992+#21629+#20196+#65292+#36739+#23567+#23631+#24149+#20063+#33021+#26597+#30475+#23436+#25972+#33756+#21333+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#21363+#26102+#32534+#36753+#21482+#22312+#24403+#21069+#32534+#36753+#27573+#33853+#26174+#31034+#28304+#30721+#65292+#20854+#20182+#27573+#33853+#20445+#25345+#25490+#29256+#65292+#20943+#23569+#37325;

Result:=Result+#22797+#20869+#23481+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#25193+#22823+#23485+#23631+#27491+#25991+#21306+#22495+#65292+#35843+#25972+#27491+#25991+#12289+#20195+#30721+#21644+#29366+#24577+#26639+#23383+#21495+#65292+#25991+#20214+#21015+#34920+#26356+#32039+#20945+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#23433+#35013+#26102+#21487+#36873+#25321+#26159+#21542+#25226+' Vex '+#21152+#20837+' Markdown '+#25171+#24320+#26041+#24335+#65292+#20043+#21518+#21551+#21160+#19981+#20250+#25797+#33258+#37325+#26032+#27880+#20876+#12290+#65288+'v1.5.8'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#35760+#20303+#35270+#22270+#12289+#23548+#22270+#12289+#33258+#21160+#37197+#23545+#12289+#21160+#25928+#12289+#19987+#27880+#21644+#25171+#23383+#26426+#27169+#24335+#30340+#35774+#32622+#65307+#20999+#25442+#25991+#26723+#26102+#20943+#23569+#37325+#22797+#21152+#36733+#12290+#65288+'v1.5.8'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20462+#27491+#25302+#21160+#20391+#26639+#20998+#38548+#32447+#21518+#20986+#29616+#31354+#30333+#12289+#27491+#25991+#38169+#20301+#65292+#20197+#21450+' MCP '+#35774+#32622+#26080+#27861+#20851+#38381+#30340+#38382;

Result:=Result+#39064+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20462+#27491+#27973+#33394+#32972+#26223+#19979+#20195+#30721+#25991+#23383+#19981+#28165+#26970+#30340+#38382+#39064+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20462+#27491+#37096+#20998+#31995+#32479+#19979+#25991+#20214+#36335+#24452+#35782+#21035+#38169+#35823+#65292+#20197+#21450+#25353+#38062+#24748+#20572+#21518+#25991+#23383+#19981+#28165+#26970+#30340+#38382+#39064+#12290+#65288+'v1.5.8'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20999+#25442+#35821+#35328+#21518+#65292+#32534+#36753+#22120+#21491+#38190+#33756+#21333+#21644+#20869+#32622+#31383+#21475+#20063+#21450+#26102+#26356+#26032+#12290+#65288+'v1.5.6'+#65289+#10+#10+'- '+#10060+'['+#21024+#38500+']-'+#31227+#38500+#24403+#26102+#37325+#22797+#30340+#28304+#30721+#24182+#25490+#39044+#35272+#20837+#21475+#65292+#28304+#30721+#19982+#38405+#35835+#20998+#21035+#25552+#20379+#29420+#31435+#35270+#22270+#12290+#10+#10+#10+#10+'## V1.5.5'+#65288+'2026-10-15'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#23548+#22270+#25903+#25345+#20840+#25991+#12289+#25240+#21472+#12289+#32553+#25918+#21644+#23450+#20301+#65292;

Result:=Result+#21487+#35843+#25972+#27573+#33853+#25688+#35201+#38271+#24230+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25552+#20379+#21487+#20132+#20114+#30340+#26032+#25163+#24341+#23548+#65292+#28436+#32451+#32467+#26463+#21518+#24674+#22797+#21407+#26469+#30340+#25991+#26723+#21644+#35774+#32622+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#24037+#20316+#21306+#25353+#32534+#36753+#12289+#38405+#35835+#21644+#23548+#22270+#32452+#32455+#65292+#32534+#36753+#21306+#21487+#36873+#25321+#21363+#26102+#32534+#36753+#25110+#28304+#30721+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#26631+#39064+#26639+#38598+#20013+#36873+#25321+#37197+#33394+#12289+#27973+#28145+#27169+#24335+#21644+#35821+#35328+#65292+#24182+#20998+#21035+#35760+#20303+#36873+#25321+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#34920+#26684+#26681+#25454+#20869+#23481+#20998+#37197+#21015+#23485+#65292+#20943+#23569+#21491+#20391+#22810+#20313+#31354+#30333+#65307+#21363+#26102+#32534+#36753+#25903+#25345+#36328+#27573+#25764+#38144+#21644+#37325+#20570+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#25913+#21892+' macOS '+#19979+#35821+#35328+#21644+#20869+#32622+#24110+#21161+#25991;

Result:=Result+#26723+#30340+#21152+#36733+#12290+#10+#10+#10+#10+'## V1.5.4'+#65288+'2026-10-14'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#21457+#29616+#26032+#29256+#21518+#21487+#30452+#25509+#19979+#36733+#23433+#35013+#21253+#65292+#25903+#25345+#21462+#28040+#12289+#37325+#35797+#21644+#19979+#36733+#23436+#25972+#24615+#26816+#26597+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#31616+#20307+#20013+#25991+#12289+#32321+#20307+#20013+#25991+#12289+#33521+#25991+#21644+#26085+#25991+#21487+#30452+#25509+#20999+#25442+#65292+#30028+#38754+#27169+#24335+#19982+#37197+#33394+#20998+#21035+#20445+#23384+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#34920+#26684+#25353+#20869+#23481+#20998+#37197+#21015+#23485+#65292+#31364+#31383+#21475+#21644+#38271+#35789+#20063+#33021+#27491+#24120+#26174+#31034+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#23433+#35013+#21253+#25552+#20379+' Markdown '+#25991+#20214+#22270+#26631+#21644+#25171+#24320+#26041+#24335+#20505+#36873+#65292+#20445+#30041+#29992+#25143+#21407+#26377+#40664+#35748+#24212+#29992+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20462+#27491+#20027+#31383+#21475+#39030+#37096+#22810+#20313;

Result:=Result+#31354+#30333+#65292+#20197+#21450+#20851+#20110+#21644+#26410+#20445+#23384+#25552+#31034+#26080+#27861+#27491+#24120+#25171+#24320+#30340+#38382+#39064+#12290+#10+#10+#10+#10+'## V1.5.3'+#65288+'2026-10-08'+#65289+#10+#10+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#25991+#20214+#26641+#25913+#20026+#32039+#20945+#21333+#34892+#26174+#31034+#65292+#32479+#19968+#23618+#32423+#32553+#36827+#21644+#22270+#25991+#23545+#40784+#65292+#38271+#25991+#20214+#21517+#30465+#30053+#65292+#23436+#25972+#20449+#24687+#21487+#24748+#20572+#26597+#30475+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#35843+#25972+#26631+#39064+#26639+#12289+#20391+#26639+#39029+#31614+#12289+#25991+#20214+#34892+#21644+#29366+#24577+#26639+#30340+#38388+#36317+#21450+#37197+#33394+#12290+#65288+'v1.5.2'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20462+#27491+#36830+#32493+#20999+#25442+#25991+#26723+#26102+#21487+#33021+#20986+#29616+#30340+#26174+#31034+#24322+#24120+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20462+#27491+#20391+#26639+#26174+#31034+#21364+#27809+#26377+#23485+#24230+#12289+#25991+#20214+#34892+#37197+#33394+#24322+#24120+#65292+#20197+#21450+#26410+#20462;

Result:=Result+#25913+#25991+#26723+#34987+#35823+#21028+#20026+#24050+#20462+#25913+#30340+#38382+#39064+#12290+#65288+'v1.5.2'+#65289+#10+#10+#10+#10+'## V1.5.1'+#65288+'2026-10-07'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#36755+#20837+#25104+#23545+#31526+#21495+#12289+#24555+#36895+#25171+#24320+#25991+#26723+#12289+#25302+#20837+#22270+#29255+#12289+#22797+#21046+#20026+#32431+#25991+#26412+#65292+#20197+#21450+#28857+#20987+#20219+#21153+#26694+#20462+#25913+#23436+#25104+#29366+#24577+#12290+#65288+'v1.5.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#19987+#27880+#27169+#24335+#38544+#34255+#24178+#25200+#21306+#22495+#65292+#25171+#23383+#26426+#27169+#24335+#35753+#24403+#21069+#36755+#20837+#34892+#20445+#25345+#22312+#35270+#37326+#20013+#37096+#12290+#65288+'v1.5.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#26597+#25214+#12289+#25991+#20214+#37325+#21629+#21517+#12289+#25991+#26723+#23646+#24615+#31561+#25805+#20316+#38598+#20013+#22312+#24212+#29992+#20869+#24377+#31383+#23436+#25104+#65292+#20943+#23569+#29420+#31435+#31383+#21475+#12290+#65288+'v1.5.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#37325+#21629+#21517+#26102+#33258;

Result:=Result+#21160+#36873+#20013+#25991+#20214+#21517+#65292+#25903+#25345+' Enter '+#30830+#35748+#21644+' Esc '+#21462+#28040+#12290+#65288+'v1.5.0'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20027+#39064+#12289+#33756+#21333+#12289+#20391+#26639+#21644+#29366+#24577+#26639+#26356+#21327+#35843+#65292+#21160+#25928+#21487+#32479+#19968+#20851+#38381+#12290+#65288+'v1.5.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20462+#22797+#19978+#19968+#29256+#26412+#23433+#35013+#21253+#26410+#33021+#27491+#24120+#29983+#25104+#30340+#38382+#39064+#12290+#10+#10+#10+#10+'## V1.4.0'+#65288+'2026-10-06'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#27491+#25991+#21487+#26174+#31034+' Mermaid '+#27969+#31243+#22270+#12289+#26102+#24207+#22270+#31561+#22270+#34920+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#26410+#20445+#23384+#30830+#35748+#12289+#38169+#35823+#25552+#31034+#21644+#25991+#20214+#37325+#21629+#21517+#32479+#19968+#22312+#24212+#29992+#20869+#26174+#31034+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20445+#23384+#12289+#23548+#20986+#12289+#22797+#21046+#21644+#37325+#21629+#21517+#23436+#25104+#21518+#32473+#20986+#31616+#30701+#25552;

Result:=Result+#31034+#65292+#19981+#25171+#26029+#32487+#32493+#20889+#20316+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#25913+#21892+#28145+#33394+#27169+#24335+#21551+#21160+#26102+#38378+#30333+#65292+#20197+#21450+#37096+#20998+#20027+#39064+#39068+#33394+#19981+#19968+#33268+#30340+#38382+#39064+#12290+#10+#10+#10+#10+'## V1.3.4'+#65288+'2026-10-04'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25552+#20379+' Windows x64'+#12289+'Linux x64/ARM64'+#12289+'macOS Intel/Apple Silicon '+#20116+#31181+#23433+#35013+#21253+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#20851+#20110+#31383+#21475+#21487+#26816+#26597+#26032+#29256+#24182+#25171+#24320+#19979+#36733+#39029+#38754+#12290+#65288+'v1.3.1'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20248+#21270+#21508+#24179+#21488+#21551+#21160+#19982+#20869+#23384+#20351+#29992+#65292+#23578+#26410+#25903+#25345+#30340+#25805+#20316+#20250+#32473+#20986+#26126+#30830+#25552+#31034+#12290+#65288+'v1.3.3'+#65289+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#35774+#32622+#21644+#24212+#29992+#25968+#25454+#20445+#23384+#21040+#21508+#31995+#32479+#30340+#26631+#20934+#30446+#24405+#65292+#39318+#27425+#21551;

Result:=Result+#21160+#26102+#36801+#31227+#26087+#25968+#25454+#24182+#20445+#30041+#22791+#20221+#12290+#65288+'v1.3.2'+#65289+#10+#10+#10+#10+'## V1.3.0'+#65288+'2026-10-02'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-MCP '+#25903+#25345+#26597+#25214+#26367+#25442+#12289+#25764+#38144+#37325+#20570+#12289+#21015+#20986+#25991+#20214+#21644+#26032+#24314+#25991+#26723+#65292+'AI '+#25805+#20316+#21487+#22312+#24212+#29992+#20013+#32487+#32493+#25764+#38144+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-MCP '+#21487+#35835+#21462+#25480+#26435+#33539+#22260+#20869+#30340+#25991+#26723+#65292+#25552+#20379+#24120+#35265+' AI '+#23458+#25143+#31471+#30340+#36830+#25509+#35828+#26126+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-MCP '+#25805+#20316+#23457+#35745+#20250+#20445+#30041+#21040+#37325+#21551+#21518+#65292+#29366+#24577+#26639+#23454+#26102+#26174+#31034+#26381+#21153+#26159+#21542+#36816+#34892+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-MCP '+#26412+#22320+#26381+#21153+#21487+#36830+#25509+' AI '+#23458+#25143+#31471+#65292+#35835+#21462+#21644+#32534+#36753+#25480+#26435+#25991+#26723+#65292+#37325+#35201+#25805+#20316+#20808+#30830+#35748+#12290;

Result:=Result+#65288+'v1.2.0'+#65289+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#21487+#25171+#24320+#25972+#20010+#25991+#20214+#22841+#65292+#33258+#21160+#21047+#26032+#26032+#22686+#12289+#21024+#38500+#21644+#37325+#21629+#21517+#30340+#25991+#20214+#65292+#24182+#24674+#22797+#19978+#27425+#24037+#20316+#21306+#12290+#65288+'v1.2.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#25913+#21892+' Windows '+#23433+#35013+#21518+#30340+#35774+#32622+#20445+#23384+#65292+#36991+#20813+#37325+#21551+#21518+#20027+#39064+#31561+#20559+#22909+#20002+#22833+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20462+#27491+#27491+#24335+#29256+#26412+#20013+#37096+#20998+#33756+#21333+#26080+#27861+#28857+#20987+#65292+#20197+#21450+#22270+#29255+#35828+#26126+#12289+#22823+#32434+#35282+#26631+#21644+#20195+#30721+#25991+#23383+#19981+#28165+#26970+#30340+#38382+#39064+#12290+#65288+'v1.2.0'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#22810+#20010+#31383+#21475+#21516+#26102+#20351+#29992+#26102+#65292+#20445+#23384+#33258+#24049+#30340+#35774+#32622+#19981+#20250+#35206+#30422+#20854+#20182+#31383+#21475+#21018+#20570+#30340+#20462+#25913+#12290+#65288+'v1.2.0'+#65289+#10;

Result:=Result+#10+'- '+#128027+'['+#20462+#22797+']-MCP '+#25171+#24320+#20854+#20182+#25991+#26723+#21069+#20808+#30830+#35748+#26410+#20445+#23384+#20869+#23481+#65292+#20462+#27491+#26356+#26032+#26085+#24535+#26080+#27861+#25171+#24320+#30340+#38382+#39064+#12290+#65288+'v1.2.0'+#65289+#10+#10+#10+#10+'## V1.1.2.3'+#65288+'2026-06-08'+#65289+#10+#10+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#31616+#21270+#24182+#25918+#22823+' Vex '+#22270+#26631+#65292+#20219+#21153+#26639+#23567+#23610+#23544+#19979+#26356+#23481+#26131+#36776+#35748+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#32479+#19968+#20869+#32622+#20013+#25991+#24110+#21161+#21644+#25991+#26723+#20837+#21475+#65292+#20943+#23569+#37325+#22797+#20869+#23481+#12290+#65288+'v1.1.2.2'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#25991+#20214+#22841+#20013+#30340+#25991+#26723+#21464+#21270+#20250+#21450+#26102+#21047+#26032+#65292+'MCP '+#35774+#32622+#21644+#25805+#20316+#25552+#31034+#38543+#30028+#38754+#35821+#35328+#20999+#25442+#12290+#65288+'v1.1.2.2'+#65289+#10+#10+#10+#10+'## V1.1.2.1'+#65288+'2026-06-02'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#26356+#26032+#24212+#29992+#22270;

Result:=Result+#26631+#65292+#25913+#21892+#20219+#21153+#26639+#21644+#31383+#21475+#20013+#30340+#26174+#31034+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#35843+#25972+#33756+#21333+#12289+#39029+#31614+#12289+#28378+#21160+#26465+#21644+#25552+#31034+#26694+#65292+#27973+#28145+#33394+#19979+#26356+#21327+#35843+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#26368+#36817+#25991+#20214+#21487+#24748+#20572+#26597+#30475+#23436+#25972+#36335+#24452+#65292+#21516+#21517+#25991+#20214+#26356+#23481+#26131+#21306+#20998+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#20851+#20110+#21644+#40483+#35874+#31383+#21475+#26356+#32039+#20945+#65292+#32593+#31449+#19982+#25991+#26723+#38142+#25509+#21487+#30452+#25509+#25171+#24320+#12290+#10+#10+#10+#10+'## V1.1.2'+#65288+'2026-05-27'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#20174+#32593+#39029+#31896+#36148+#20869+#23481+#26102+#65292+#21487+#20248+#20808+#36716+#25442+#20026+' Markdown'+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25903+#25345+#23548+#20986+' Word '+#25991+#26723+#65292+#23548+#20986+#21518+#21487+#25171+#24320+#25991+#20214+#25152+#22312+#20301+#32622+#12290+#65288+'v1.1.1'+#65289+#10;

Result:=Result+#10+'- '+#9889+'['+#20248+#21270+']-PDF '+#27491+#25991+#21487+#36873+#25321+#21644+#22797+#21046+#65292+'PDF '+#19982+' Word '+#20445+#30041+#22270+#29255+#65292+#26041+#20415+#31163+#32447+#38405+#35835+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#22797+#21046+#21040+#24494+#20449+#20844+#20247+#21495+#12289+#30693+#20046+#21644+#31232+#22303+#25496+#37329+#26102+#20445+#30041+#24403+#21069+#25490+#29256+#12289+#22270+#29255+#21644+#34920+#26684+#26679+#24335+#12290+#65288+'v1.1.1'+#65289+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#20462+#27491+#21516+#19968+#34892+#20013+#21152+#31895+#12289+#26012+#20307+#21644+#21024+#38500+#32447+#26174+#31034+#19981+#27491+#30830+#65292+#20197+#21450+#20013+#25991+#21152+#31895+#22833+#25928+#30340+#38382+#39064+#12290+#10+#10+'- '+#128027+'['+#20462+#22797+']-'+#38480+#21046+#26597+#25214+#26639+#30340+#36229+#38271+#36755+#20837+#65292+#36991+#20813+#25745+#20081+#30028+#38754+#65307+#20462+#27491+#32593+#39029+#31896+#36148+#26102+#20986+#29616+#21407+#22987+' HTML '+#30340+#38382+#39064+#12290+#65288+'v1.1.1'+#65289+#10+#10+#10+#10+'## V0.1.0'+#65288+'2026-05-22'+#65289+#10+#10+#10+#10+'- '+#10024+'['+#26032+#22686;

Result:=Result+']-'+#25552+#20379+' Markdown '+#32534+#36753+#12289+#39044+#35272+#12289+#25991+#20214+#21015+#34920+#21644+#25991+#26723+#22823+#32434+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25903+#25345+#26032+#24314+#12289+#25171+#24320+#12289+#20445+#23384+#12289+#21478+#23384+#20026+#12289+#37325+#21629+#21517+#19982+#21024+#38500+#25991+#26723+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25903+#25345+#26597+#25214+#26367+#25442+#12289+#21306+#20998+#22823+#23567+#20889+#12289+#25972+#35789+#21644+#27491+#21017+#21305+#37197+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25903+#25345+#33258+#21160+#24310+#32493+#21015+#34920+#19982+#32553+#36827+#65292+#20197+#21450+#20219+#21153+#21015+#34920+#12289+#20195+#30721+#39640+#20142+#21644+#26412+#22320+#22270+#29255+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25903+#25345+' HTML'+#12289+#25171+#21360+#39044+#35272+#12289+'PNG'+#12289+'PDF '+#21644+' Word '+#23548+#20986+#65292+#20197+#21450+#22797+#21046+#21040+#24120+#35265+#20889+#20316+#24179+#21488+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25552+#20379+#37197+#33394+#12289+#27491+#25991+#25490+#29256+#12289+#34892+#21495+#12289+#29366;

Result:=Result+#24577+#26639+#21644+#31383+#21475+#32622+#39030+#36873+#39033+#12290+#10+#10+'- '+#10024+'['+#26032+#22686+']-'+#25552+#20379+#26032+#25163+#24341+#23548+#12289+#24555+#36895+#24320+#22987+#12289+#40483+#35874+#65292+#20197+#21450+#31616+#20307+#20013+#25991+#12289+#32321+#20307+#20013+#25991+#12289+#33521+#25991+#21644+#26085+#25991+#30028+#38754+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#22806+#37096+#20462+#25913+#20250+#33258+#21160+#21047+#26032+#65292+#23384+#22312+#26410+#20445+#23384+#20869+#23481+#26102+#20808+#20445+#25252+#24403+#21069+#32534+#36753+#12290+#10+#10+'- '+#9889+'['+#20248+#21270+']-'+#25913+#21892+#38271+#25991+#26723+#30340+#32479+#35745+#12289+#25991+#26723+#32467+#26500+#25195+#25551+#12289+#26597+#25214+#21644+#39044+#35272+#21709+#24212+#12290+#10+#10;
end;

function VChangelogLoad: Boolean;

var Text, Line: String; I: Integer;

begin

  if not VChangelogLoaded then begin

    VChangelogLoaded:=True;

    Text:=VChangelogEmbedded+#10;

    for I:=1 to Length(Text) do

      if Text[I]=#10 then begin

        if Copy(Line,1,4)='## V' then VAddRelease(Line)

        else if (VReleaseCount>0) and (Copy(VTrimText(Line),1,2)='- ') then

          VReleaseBodies[VReleaseCount-1]:=VReleaseBodies[VReleaseCount-1]+VTrimText(Line)+#10;

        Line:='';

      end else if Text[I]<>#13 then Line:=Line+Text[I];

  end;

  Result:=VReleaseCount>0;

end;

function VVisibleReleases(const Installed: String): Integer;

var I: Integer;

begin

  Result:=0;

  if not VChangelogLoad then exit;

  for I:=0 to VReleaseCount-1 do

    if (Installed='') or VIsOlder(Installed,VReleaseVersions[I]) then begin

      if Result>High(VShownReleases) then break;

      VShownReleases[Result]:=I; Result:=Result+1;

    end;

  if Result=0 then

    for I:=0 to VReleaseCount-1 do

      if VReleaseVersions[I]='{#AppVersion}' then begin VShownReleases[0]:=I; Result:=1; break; end;

end;

function VPackageReleaseDate: String;

var I: Integer;

begin

  Result:='';

  if not VChangelogLoad then exit;

  for I:=0 to VReleaseCount-1 do

    if VReleaseVersions[I]='{#AppVersion}' then begin Result:=VReleaseDates[I]; exit; end;

end;

function VRTFColor(Color: TColor): String;

begin

  Result:='\red'+IntToStr(Color and $FF)+'\green'+IntToStr((Color shr 8) and $FF)+'\blue'+IntToStr((Color shr 16) and $FF);

end;

function VRTFText(const Text: String): String;

var I, Code: Integer;

begin

  Result:='';

  for I:=1 to Length(Text) do

    if (Text[I]='\') or (Text[I]='{') or (Text[I]='}') then Result:=Result+'\'+Text[I]

    else begin

      Code:=Ord(Text[I]);

      if Code>127 then begin

        if Code>32767 then Code:=Code-65536;

        Result:=Result+'\u'+IntToStr(Code)+'?';

      end else Result:=Result+Text[I];

    end;

end;

                                           

                                                                             

                                     

function VTagHighlight(Color: Integer): String;

begin

  if Color=3 then Result:='\highlight5'

  else if Color=4 then Result:='\highlight6'

  else Result:='';

end;

function VSoftColor(Color: TColor): TColor;

var R, G, B: Integer;

begin

  R:=(Color and $FF); G:=((Color shr 8) and $FF); B:=((Color shr 16) and $FF);

  R:=(R+3*(VSurface and $FF)) div 4;

  G:=(G+3*((VSurface shr 8) and $FF)) div 4;

  B:=(B+3*((VSurface shr 16) and $FF)) div 4;

  Result:=R or (G shl 8) or (B shl 16);

end;

function VRTFBullet(const Line: String): String;

var Tag, Text, Rest: String; Open, Close, Color: Integer;

begin

  Text:=VTrimText(Copy(Line,3,Length(Line)));

  Result:='\pard\sa70\fs18';

  Open:=VCharPos(Text,'['); Close:=VCharPos(Text,']');

  if (Open>0) and (Open<=3) and (Close>Open) then begin

    Tag:=VTrimText(Copy(Text,Open+1,Close-Open-1));

    Rest:=VTrimText(Copy(Text,Close+1,Length(Text)));

                                                   

    if Copy(Rest,1,1)='-' then Rest:=VTrimText(Copy(Rest,2,Length(Rest)));

    Color:=2;

    if Tag='新增' then Color:=3;

    if Tag='修复' then Color:=4;

                                                

    Result:=Result+'\cf'+IntToStr(Color)+VTagHighlight(Color)+'\fs16 ['+VRTFText(Tag)+']\fs18\highlight0\cf2  '+VRTFText(Rest);

  end else Result:=Result+'\cf2 '+VRTFText(Text);

  Result:=Result+'\par ';

end;

procedure VRenderChangelog(const Installed: String);

var RTF, Body, Line, Key: String; I, J, Index, Shown: Integer;

begin

  VShownCount:=VVisibleReleases(Installed);

  Shown:=VShownCount;

  if (not VChangelogEarlier) and (Shown>1) then Shown:=1;

  Key:=Installed+'|'+IntToStr(Shown);

  if VLogRenderedFor=Key then exit;

  VLogRenderedFor:=Key;

  RTF:='{\rtf1\ansi\deff0\uc1{\colortbl;'+VRTFColor(VText)+';'+VRTFColor(VMuted)+';'+

    VRTFColor(VAccent)+';'+VRTFColor(VDanger)+';'+VRTFColor(VSoftColor(VAccent))+';'+

    VRTFColor(VSoftColor(VDanger))+'}{\fonttbl{\f0 '+VFontFace(False)+';}}\f0\fs18 ';

  if VShownCount=0 then RTF:=RTF+'\pard\sa70\cf2 '+VRTFText(CustomMessage('VChangelogEmpty'))+'\par '

  else for I:=0 to Shown-1 do begin

    Index:=VShownReleases[I];

    RTF:=RTF+'\pard\sb180\sa80\fs20\cf1\b '+VRTFText('V'+VReleaseVersions[Index])+

      '\b0\cf2  '+VRTFText(VReleaseDates[Index])+'\par ';

    Body:=VReleaseBodies[Index]+#10; Line:='';

    for J:=1 to Length(Body) do

      if Body[J]=#10 then begin

        if Line<>'' then RTF:=RTF+VRTFBullet(Line);

        Line:='';

      end else if Body[J]<>#13 then Line:=Line+Body[J];

  end;

  VLogMemo.RTFText:=RTF+'}';

end;

procedure VPaintBackground;

var Canvas: TCanvas; Saved, I: Integer;

begin

  VBack.Bitmap.Width:=WizardForm.ClientWidth; VBack.Bitmap.Height:=WizardForm.ClientHeight;

  Canvas:=VBack.Bitmap.Canvas;

  Canvas.Brush.Color:=VSurface; Canvas.Pen.Color:=VSurface;

  Canvas.Rectangle(0,0,VBack.Bitmap.Width,VBack.Bitmap.Height);

  Canvas.Brush.Color:=VBrand; Canvas.Pen.Color:=VBrand;

  Canvas.Rectangle(ScaleX(1),ScaleY(1),ScaleX(180),VBack.Bitmap.Height-ScaleY(1));

  Saved:=VSaveDC(Canvas.Handle);

  VClipRect(Canvas.Handle,ScaleX(1),ScaleY(1),ScaleX(180),VBack.Bitmap.Height-ScaleY(1));

  Canvas.Brush.Style:=bsClear;

  Canvas.Pen.Color:=$DAE4D7;

  if VSurface<>clWhite then Canvas.Pen.Color:=$32402A;

  Canvas.Ellipse(ScaleX(-179),VBack.Bitmap.Height-ScaleY(210),ScaleX(261),VBack.Bitmap.Height+ScaleY(230));

  VRestoreDC(Canvas.Handle,Saved); Canvas.Brush.Style:=bsSolid;

  if (WizardForm.CurPageID=wpWelcome) and VExpanded and not VLicenseOpen then begin

    VRound(Canvas.Handle,ScaleX(209),ScaleY(82),ScaleX(402),ScaleY(177),7,VLine,True);

    Canvas.Pen.Color:=VLine; Canvas.MoveTo(ScaleX(210),ScaleY(125)); Canvas.LineTo(ScaleX(610),ScaleY(125));

    VRound(Canvas.Handle,ScaleX(222),ScaleY(138),ScaleX(310),ScaleY(38),8,VField,False);

    VRound(Canvas.Handle,ScaleX(222),ScaleY(138),ScaleX(310),ScaleY(38),8,VLine,True);

  end;

  if VIsMaintenance and not VDetailsOpen and not VLicenseOpen then begin

    VRound(Canvas.Handle,ScaleX(209),ScaleY(118),ScaleX(402),ScaleY(72),8,VSoft,False);

    VRound(Canvas.Handle,ScaleX(209),ScaleY(118),ScaleX(402),ScaleY(72),8,VLine,True);

  end;

  if VIsMaintenance and VChangelogOpen and not VLicenseOpen then begin

                                  

    Canvas.Brush.Color:=VSoft; Canvas.Pen.Color:=VSoft;

    Canvas.Rectangle(ScaleX(640),ScaleY(1),VBack.Bitmap.Width,VBack.Bitmap.Height-ScaleY(1));

    Canvas.Pen.Color:=VLine; Canvas.MoveTo(ScaleX(640),ScaleY(1));

    Canvas.LineTo(ScaleX(640),VBack.Bitmap.Height-ScaleY(1));

    if VLogMore.Visible then begin

      Canvas.MoveTo(ScaleX(656),VBack.Bitmap.Height-ScaleY(46));

      Canvas.LineTo(VBack.Bitmap.Width-ScaleX(16),VBack.Bitmap.Height-ScaleY(46));

    end;

  end;

  if (WizardForm.CurPageID=wpFinished) and not VLicenseOpen then begin

    VRound(Canvas.Handle,ScaleX(392),ScaleY(74),ScaleX(36),ScaleY(36),18,VAccentSoft,False);

    VFont(Canvas.Font,20,False); Canvas.Font.Color:=VAccent; Canvas.Brush.Color:=VAccentSoft;

    Canvas.TextOut(ScaleX(401),ScaleY(78),'✓');

  end;

  if VLicenseOpen then

    VRound(Canvas.Handle,ScaleX(208),ScaleY(88),ScaleX(404),ScaleY(202),7,VSoft,False);

  VRound(Canvas.Handle,0,0,VBack.Bitmap.Width,VBack.Bitmap.Height,8,VLine,True);

                                       

  VInvalidate(WizardForm.Handle,0,False);

  for I:=0 to 9 do

    if (VButtons[I]<>nil) and VButtons[I].Visible then VInvalidate(VButtons[I].Handle,0,False);

end;

procedure VDrawProgress;

var Position, Pixel, Percent: Integer;

begin

  Pixel:=VProgressShown*ScaleX(402) div 10000;

  Percent:=VProgressShown div 100;

  if (Pixel=VProgressPixel) and (Percent=VProgressPercent) then exit;

  VProgressPixel:=Pixel; VProgressPercent:=Percent;

  VPercent.Caption:=IntToStr(Percent)+'%';

  Position:=VProgressShown*402 div 10000;

  if Position<18 then Position:=18; if Position>384 then Position:=384;

  VBounds(VPercent,209+Position-18,120,36,18);

  if VProgressFrame.Width<>ScaleX(402) then VProgressFrame.Width:=ScaleX(402);

  if VProgressFrame.Height<>ScaleY(5) then VProgressFrame.Height:=ScaleY(5);

  VProgressFrame.Canvas.Brush.Color:=VSurface;

  VProgressFrame.Canvas.Pen.Color:=VSurface;

  VProgressFrame.Canvas.Rectangle(0,0,VProgressFrame.Width,VProgressFrame.Height);

  VRound(VProgressFrame.Canvas.Handle,0,0,VProgressFrame.Width,VProgressFrame.Height,3,VSoft,False);

  if Pixel>0 then VRound(VProgressFrame.Canvas.Handle,0,0,Pixel,VProgressFrame.Height,3,VAccent,False);

                                          

  VProgressBar.Bitmap.Assign(VProgressFrame);

#ifdef CodeWFSetupFixture

  Log('VEX FIXTURE progress='+IntToStr(VProgressShown)+' target='+IntToStr(VProgressTarget));

#endif

end;

procedure VAdvanceProgress;

var Elapsed: LongWord; T, Remaining: Extended;

begin

  Elapsed:=VTickCount-VProgressStarted;

  if (Elapsed>=160) or not VProgressAnimated then begin

    VProgressShown:=VProgressTarget;

    VKillTimer(WizardForm.Handle,42);

  end else begin

    T:=Elapsed/160.0; Remaining:=1-T;

    VProgressShown:=VProgressFrom+Round((VProgressTarget-VProgressFrom)*(1-Remaining*Remaining*Remaining));

  end;

  VDrawProgress;

end;

procedure VLayout;

var Page, Height, Width, I, ButtonY, BrandY, NextWidth, PillWidth, PillX, TextWidth: Integer;

  Home, Finished, Installing, Maintenance, Main, Panel: Boolean;

  Region: LongWord; TextBounds: TVRect; Selected: Integer;

  InstalledVersion, InstalledPath, InstalledOn, PackageDate, VFixLog, VFixClass: String;

begin

  if not VInitialized then exit;

  Page:=WizardForm.CurPageID;

  Home:=Page=wpWelcome; Finished:=Page=wpFinished; Installing:=Page=wpInstalling;

  Maintenance:=VIsMaintenance; Main:=not VLicenseOpen;

  Height:=360;

  if Maintenance and VDetailsOpen then Height:=620;

  if not Home and not Finished and not Installing and not Maintenance then Height:=560;

                                        

  Width:=640;

  Panel:=Main and Maintenance and VChangelogOpen;

  if Panel then Width:=960;

  VWindowWidth:=Width;

  WizardForm.ClientHeight:=ScaleY(Height);

  WizardForm.ClientWidth:=ScaleX(Width);

  Region:=VRegion(WizardForm.ClientWidth,WizardForm.ClientHeight);

  if VSetRegion(WizardForm.Handle,Region,True)=0 then VDeleteObject(Region);

  VBounds(VBack,0,0,Width,Height);

  VTitle.Visible:=False;

  BrandY:=(Height-135) div 2;

  VMark.Visible:=True; VName.Visible:=True;

  VBounds(VMark,63,BrandY,56,56); VBounds(VName,17,BrandY+74,148,30);

  VName.Caption:='维刻 Vex'; VName.Alignment:=taCenter; VFont(VName.Font,20,True);

  VBounds(VClose,Width-46,0,46,32);

  VSlogan.Visible:=True; VSlogan.Alignment:=taCenter; VSlogan.WordWrap:=True;

  VBounds(VSlogan,17,BrandY+119,148,34); VFont(VSlogan.Font,12,False);

  VStatus.Visible:=Main; VStatus.Alignment:=taLeftJustify; VFont(VStatus.Font,22,True);

  VBounds(VStatus,209,30,402,34);

  VDescription.Visible:=Main and (Installing or Finished);

  VDescription.Alignment:=taLeftJustify; VFont(VDescription.Font,14,False);

  VBounds(VDescription,209,71,402,26);

  InstalledPath:=CWMRepairPath;

                                  

  Selected:=VSelectedRegistration;

  if Selected>=0 then InstalledPath:=CWMRegistrations[Selected].AppPath;

  InstalledVersion:=VRegisteredVersion(Selected);

  VUpgradeAvailable:=VIsOlderVersion(InstalledVersion);

  if Home then VStatus.Caption:=CustomMessage('VWelcome');

  if Installing then begin VStatus.Caption:=CustomMessage('VInstalling'); VDescription.Caption:=CustomMessage('VInstallingIntro'); end;

  if Finished then begin VStatus.Caption:=CustomMessage('VFinished'); VDescription.Caption:=CustomMessage('VFinishedIntro'); end;

  if Installing and VRepairing then begin

    if VUpgradeAvailable then VStatus.Caption:=CustomMessage('VUpgrading')

    else VStatus.Caption:=CustomMessage('VRepairing');

  end;

  if Finished and VRepairing then VStatus.Caption:=CustomMessage('VRepaired');

  WizardForm.OuterNotebook.Visible:=Main and not Home and not Finished and not Installing and (not Maintenance or VDetailsOpen);

  VBounds(WizardForm.OuterNotebook,208,242,404,280);

  VBounds(WizardForm.InnerPage,0,0,404,280); VBounds(WizardForm.InnerNotebook,0,0,404,280);

  for I:=0 to WizardForm.InnerNotebook.PageCount-1 do VBounds(WizardForm.InnerNotebook.Pages[I],0,0,404,280);

  if Maintenance then begin

    CWMPage.SubCaptionLabel.Visible:=False;

    VBounds(CWMPage.CheckListBox,0,0,404,85); VFont(CWMPage.CheckListBox.Font,12,False);

    VBounds(CWMLocationLabel,0,94,404,20); VFont(CWMLocationLabel.Font,12,False);

    VBounds(CWMLocation,0,120,404,136); VFont(CWMLocation.Font,12,False);

    VStatus.Caption:=FmtMessage(CustomMessage('VPackage'),['{#AppVersion}']);

    VBounds(VStatus,209,56,240,34);

#ifdef CodeWFSetupFixture

    if Maintenance then Log('VEX FIXTURE heading='+VStatus.Caption);

#endif

    if (CWMRepairPath='') or VMigrationNeeded then begin

      VDescription.Visible:=Main and not VDetailsOpen;

      VDescription.Caption:=CustomMessage('VRegistrationIntro');

      if VMigrationNeeded then VDescription.Caption:=CustomMessage('VMigrationIntro');

      VBounds(VDescription,209,228,402,54); VFont(VDescription.Font,12,False);

    end;

  end;

                                                                
  VInstalled.Visible:=Main and Maintenance; VLocation.Visible:=Main and Maintenance and not VDetailsOpen;

  VBounds(VInstalled,209,29,402,18); VBounds(VLocation,222,130,376,48);

  InstalledOn:='';

  if Selected>=0 then InstalledOn:=VInstalledOn(CWMRegistrations[Selected].RootKey);

  VInstalledVersion:=InstalledVersion;

  if InstalledVersion='' then VInstalled.Caption:=CustomMessage('VInstalledUnknown')

  else if InstalledOn='' then VInstalled.Caption:=FmtMessage(CustomMessage('VInstalled'),[InstalledVersion])

  else VInstalled.Caption:=FmtMessage(CustomMessage('VInstalledOn'),[InstalledVersion,InstalledOn]);

#ifdef CodeWFSetupFixture

  if Maintenance then Log('VEX FIXTURE installed='+VInstalled.Caption);

#endif

  VLocation.Caption:=CustomMessage('VLocation')+#13#10+MinimizePathName(CWMDisplayPath(InstalledPath),VLocation.Font,ScaleX(376));

  VLocation.Hint:=CWMDisplayPath(InstalledPath); VLocation.ShowHint:=True;

                                        

  PackageDate:=VPackageReleaseDate;

  VReleasedLabel.Visible:=Main and Maintenance and (PackageDate<>'');

  VLog.Visible:=Main and Maintenance;

  VReleasedLabel.Caption:=FmtMessage(CustomMessage('VReleased'),[PackageDate]);

  VReleasedLabel.Alignment:=taRightJustify; VFont(VReleasedLabel.Font,12,False);

  if VLog.Visible then begin

    if VChangelogOpen then VLog.Caption:=CustomMessage('VChangelogHide')

    else VLog.Caption:=CustomMessage('VChangelog');

    VFont(VBack.Bitmap.Canvas.Font,12,False);

    PillWidth:=VBack.Bitmap.Canvas.TextWidth(VLog.Caption)+ScaleX(26);

    PillX:=ScaleX(640)-ScaleX(16)-PillWidth;

    VLog.SetBounds(PillX,ScaleY(58),PillWidth,ScaleY(28));

    if VReleasedLabel.Visible then begin

      TextWidth:=VBack.Bitmap.Canvas.TextWidth(VReleasedLabel.Caption)+ScaleX(4);

      VReleasedLabel.SetBounds(PillX-ScaleX(10)-TextWidth,ScaleY(63),TextWidth,ScaleY(18));

    end;

  end;

  VRenderChangelog(InstalledVersion);

  VLogTitle.Visible:=Panel; VLogMeta.Visible:=Panel; VLogMemo.Visible:=Panel;

  VLogMore.Visible:=Panel and (VShownCount>1);

  if Panel then begin

    VLogTitle.Caption:=CustomMessage('VChangelogHeading');

    if InstalledVersion='' then VLogMeta.Caption:=FmtMessage(CustomMessage('VChangelogSince'),['{#AppVersion}'])

    else VLogMeta.Caption:=FmtMessage(CustomMessage('VChangelogSinceInstalled'),['{#AppVersion}',InstalledVersion]);

    VBounds(VLogTitle,656,14,90,18); VBounds(VLogMeta,748,17,Width-748-16,18);

    if VLogMore.Visible then begin

      if VChangelogEarlier then VLogMore.Caption:=CustomMessage('VChangelogCollapse')

      else VLogMore.Caption:=FmtMessage(CustomMessage('VChangelogEarlier'),[IntToStr(VShownCount-1)]);

      VBounds(VLogMore,656,Height-38,Width-656-16,24);

    end;

    VBounds(VLogMemo,656,54,Width-656-16,Height-54-46);

    VLogMemo.Width:=ScaleX(Width-656-16)+VSystemMetric(2);

    Region:=VRectRegion(0,0,ScaleX(Width-656-16),VLogMemo.Height);

    if VSetRegion(VLogMemo.Handle,Region,True)=0 then VDeleteObject(Region);

#ifdef CodeWFSetupFixture

    Log('VEX FIXTURE changelog releases='+IntToStr(VShownCount)+' earlier='+IntToStr(Ord(VChangelogEarlier))+

      ' meta='+VLogMeta.Caption);

                                                            

                                                               

    if VShownCount>0 then begin

      VFixLog:=Copy(VReleaseBodies[VShownReleases[0]],1,240);

      StringChangeEx(VFixLog,#13,' ',True);

      StringChangeEx(VFixLog,#10,' ',True);

      Log('VEX FIXTURE newestbody='+VFixLog);

    end;

                                                               

    SetLength(VFixClass,64);

    SetLength(VFixClass,VProbeClassName(VLogMemo.Handle,VFixClass,64));

    Log('VEX FIXTURE richeditclass='+VFixClass+

      ' riched20='+IntToStr(Ord(VProbeModule('riched20.dll')<>0))+

      ' msftedit='+IntToStr(Ord(VProbeModule('msftedit.dll')<>0))+

      ' esclen='+IntToStr(Length(VRTFText('安'))));

#endif

  end;

  if not Home and not Finished and not Installing and not Maintenance then begin

    VStatus.Caption:=WizardForm.PageNameLabel.Caption;

    VDescription.Caption:=WizardForm.PageDescriptionLabel.Caption;

    VDescription.Visible:=Main; VBounds(VDescription,208,122,404,55);

    VBounds(WizardForm.OuterNotebook,208,190,404,260);

  end;

  VCustom.Visible:=Main and (Home or Maintenance);

  if Home then begin

    VCustom.Caption:=CustomMessage('VCustom');

  end else VCustom.Caption:=CustomMessage('VDetails');

  VBounds(VCustom,209,82,402,44);

  if Maintenance then VBounds(VCustom,209,196,110,26);

  WizardForm.DirEdit.Visible:=Main and Home and VExpanded;

  WizardForm.DirBrowseButton.Visible:=Main and Home and VExpanded;

  VPathLabel.Visible:=False; VScope.Visible:=False;

  VDesktop.Visible:=Main and Home and VExpanded; VAssociation.Visible:=Main and Home and VExpanded;

  VAssociationHint.Visible:=False;

  VBounds(WizardForm.DirEdit,234,148,286,20);

  VBounds(WizardForm.DirBrowseButton,538,138,60,38);

  VBounds(VDesktop,222,190,376,24); VBounds(VAssociation,222,222,376,24);

  WizardForm.ProgressGauge.Visible:=False; WizardForm.StatusLabel.Visible:=False; WizardForm.FilenameLabel.Visible:=False;

  VPercent.Visible:=Main and Installing; VProgressLabel.Visible:=False; VProgressBar.Visible:=Main and Installing;

  I:=VProgressShown*402 div 10000;

  if I<18 then I:=18; if I>384 then I:=384;

  VPercent.Alignment:=taCenter;

  VBounds(VPercent,209+I-18,120,36,18); VBounds(VProgressBar,209,146,402,5);

  if Installing then begin VProgressPixel:=-1; VDrawProgress; end;

  WizardForm.BackButton.Visible:=False;

                                                      

  WizardForm.CancelButton.Visible:=not Finished; WizardForm.CancelButton.TabStop:=Main and Installing;

  VClose.Enabled:=VLicenseOpen or not Installing or WizardForm.CancelButton.Enabled;

  VLicense.Visible:=Main and Home;

  VLicense.Enabled:=True;

  VWebsite.Visible:=Main and Maintenance;

  ButtonY:=Height-58;

                                                      

  NextWidth:=104;

  if Maintenance and ((CWMRepairPath='') or VMigrationNeeded) then NextWidth:=134;

  VBounds(WizardForm.NextButton,640-16-NextWidth,ButtonY,NextWidth,36);

  if not Main then VBounds(WizardForm.NextButton,-300,-100,NextWidth,36);

  if Main and Installing then VBounds(WizardForm.CancelButton,508,ButtonY,104,36)

  else VBounds(WizardForm.CancelButton,-200,-100,104,36);

  if Installing then WizardForm.CancelButton.Caption:=CustomMessage('VCancelInstall');

  VBounds(VWebsite,16,Height-36,148,25); VBounds(VLicense,208,ButtonY,170,36);

  if Maintenance then begin

    VBounds(VWebsite,640-16-NextWidth-8-68,ButtonY,68,36); VWebsite.Caption:=CustomMessage('VClose');

  end;

  VBounds(VModalTitle,208,38,404,34); VBounds(VLicenseMemo,220,100,380,178);

  VLicenseMemo.Width:=ScaleX(380)+VSystemMetric(2);

  Region:=VRectRegion(0,0,ScaleX(380),VLicenseMemo.Height);

  if VSetRegion(VLicenseMemo.Handle,Region,True)=0 then VDeleteObject(Region);

  TextBounds.Left:=0; TextBounds.Top:=0; TextBounds.Right:=VLicenseMemo.ClientWidth; TextBounds.Bottom:=VLicenseMemo.ClientHeight;

  VSendRect(VLicenseMemo.Handle,$00B3,0,TextBounds); VSend(VLicenseMemo.Handle,$0448,0,0);

  VBounds(VModalBack,544,ButtonY,68,36);

  VModalTitle.Visible:=VLicenseOpen; VLicenseMemo.Visible:=VLicenseOpen; VModalBack.Visible:=VLicenseOpen;

  VModalBack.Cancel:=VLicenseOpen; VModalBack.Default:=VLicenseOpen;

  WizardForm.NextButton.Default:=not VLicenseOpen; WizardForm.NextButton.TabStop:=Main and not Installing;

  WizardForm.CancelButton.Cancel:=not VLicenseOpen;

  if Home then WizardForm.NextButton.Caption:=CustomMessage('VInstall');

  if Finished then begin

    WizardForm.RunList.Visible:=False;

    VStatus.Alignment:=taCenter; VDescription.Alignment:=taCenter;

    VBounds(VStatus,209,126,402,66); VBounds(VDescription,209,203,402,27);

    VBounds(WizardForm.NextButton,358,252,104,38);

    if WizardForm.RunList.Items.Count>0 then WizardForm.NextButton.Caption:=CustomMessage('VStartWriting')

    else WizardForm.NextButton.Caption:=CustomMessage('VClose');

  end;

  if Maintenance then begin

    if CWMPage.SelectedValueIndex>0 then WizardForm.NextButton.Caption:=CustomMessage('VRemove')

    else if CWMRepairPath='' then WizardForm.NextButton.Caption:=CustomMessage('VContinueInstall')

    else if VUpgradeAvailable then WizardForm.NextButton.Caption:=CustomMessage('VUpgrade')

    else WizardForm.NextButton.Caption:=CustomMessage('VRepair');

    if VMigrationNeeded and (CWMPage.SelectedValueIndex=0) then WizardForm.NextButton.Caption:=CustomMessage('VMigrate');

  end;

  VPaintBackground;

                                  

  VRedraw(WizardForm.Handle,0,0,$0181);

end;

procedure VToggle(Sender: TObject);

begin

  if VIsMaintenance then VDetailsOpen:=not VDetailsOpen else VExpanded:=not VExpanded;

  VLayout;

end;

                                   

procedure VToggleChangelog(Sender: TObject);

begin

  VChangelogOpen:=not VChangelogOpen;

  if not VChangelogOpen then VChangelogEarlier:=False;

  VLogRenderedFor:='';

  VLayout;

  WizardForm.ActiveControl:=VLog;

end;

procedure VToggleEarlier(Sender: TObject);

begin

  VChangelogEarlier:=not VChangelogEarlier;

  VLogRenderedFor:='';

  VLayout;

  WizardForm.ActiveControl:=VLogMore;

end;

#include "Vex.License.iss"

procedure VShowLicense(Sender: TObject);

var Plain, RTF: String; I, Code: Integer; Format: TVCharFormat;

begin

  Plain:=VLicenseEmbedded;

  RTF:='{\rtf1\ansi\deff0{\fonttbl{\f0 Consolas;}}\uc1\pard\li0\ri0\fi0\sb0\sa0\sl297\slmult0\f0\fs16 ';

  for I:=1 to Length(Plain) do begin

    Code:=Ord(Plain[I]);

    if Plain[I]=#10 then RTF:=RTF+'\par '

    else if Plain[I]=#13 then begin end

    else if (Plain[I]='\') or (Plain[I]='{') or (Plain[I]='}') then RTF:=RTF+'\'+Plain[I]

    else if Code>127 then begin

      if Code>32767 then Code:=Code-65536;

      RTF:=RTF+'\u'+IntToStr(Code)+'?';

    end else RTF:=RTF+Plain[I];

  end;

  VLicenseMemo.RTFText:=RTF+'}';

  VLicenseMemo.Font.Color:=VText;

                                    

  for I:=0 to 22 do Format[I]:=0;

  Format[0]:=92; Format[1]:=$40000000; Format[5]:=VText;

  VSendCharFormat(VLicenseMemo.Handle,$0444,4,Format);

  VLicenseOpen:=True; VLayout; WizardForm.ActiveControl:=VModalBack;

end;

procedure VDismissLicense(Sender: TObject);

begin

  VLicenseOpen:=False; VLayout; WizardForm.ActiveControl:=VLicense;

end;

procedure VMaintenanceSelection(Sender: TObject);

begin CWMSelectionChanged(Sender); VLayout; end;

procedure VExit(Sender: TObject);

var I: Integer;

begin

  if VLicenseOpen then begin VDismissLicense(Sender); exit; end;

  if WizardForm.CurPageID=wpFinished then begin

    for I:=0 to WizardForm.RunList.Items.Count-1 do WizardForm.RunList.Checked[I]:=False;

    WizardForm.NextButton.OnClick(WizardForm.NextButton);

  end else if WizardForm.CurPageID<>wpInstalling then WizardForm.Close

  else if WizardForm.CancelButton.Enabled then WizardForm.CancelButton.OnClick(WizardForm.CancelButton);

end;

procedure VVisitWebsite(Sender: TObject);

var Code: Integer;

begin

  if VIsMaintenance then begin VExit(Sender); exit; end;

  #ifndef CodeWFSetupFixture

    ShellExec('open','{#VexWebsite}','','',SW_SHOWNORMAL,ewNoWait,Code);

  #endif

end;

                                            

function VIsPrimaryButton(I: Integer): Boolean;

begin

  Result:=I=0;

  if Result and VIsMaintenance then Result:=(CWMPage=nil) or (CWMPage.SelectedValueIndex<=0);

end;

procedure VPaintButton(I: Integer; DC: LongWord; Bounds: TVRect; State: LongWord);

var X,Y,Radius: Integer; Open: Boolean; TextBounds,ButtonBounds,WindowBounds: TVRect;

  Brush,Color,Foreground,PreviousFont,Pen,OldPen: LongWord; Saved: Integer;

begin

  Saved:=VSaveDC(DC);

  try

      Color:=VSurface; Foreground:=VMuted;

                                                      

      if I=5 then begin

        Color:=VAccentSoft; Foreground:=VAccent;

        if VChangelogOpen then begin Color:=VAccent; Foreground:=VOnAccent; end;

      end

      else if I=8 then begin Color:=VSurface; Foreground:=VMuted; end

      else if I=9 then begin Color:=VSoft; Foreground:=VText; end

      else if VIsPrimaryButton(I) then begin Color:=VAccent; Foreground:=VOnAccent; end;

      if (I=VHover) or ((State and 1)<>0) then begin

        Color:=VSoft; Foreground:=VAccent;

        if VIsPrimaryButton(I) then begin Color:=VAccentHover; Foreground:=VOnAccent; end;

        if (I=5) and VChangelogOpen then begin Color:=VAccentHover; Foreground:=VOnAccent; end

        else if I=5 then begin Color:=VAccentSoft; Foreground:=VAccentHover; end

        else if I=8 then begin Color:=VSurface; Foreground:=VAccent; end;

        if I=3 then begin Color:=$1C2BC4; Foreground:=clWhite; end;

      end;

      if (State and 4)<>0 then begin Color:=VSoft; Foreground:=VMuted; end;

      VGetRect(VButtons[I].Handle,ButtonBounds); VGetRect(WizardForm.Handle,WindowBounds);

      X:=ButtonBounds.Left-WindowBounds.Left; Y:=ButtonBounds.Top-WindowBounds.Top;

      VDrawingCopy(DC,0,0,Bounds.Right,Bounds.Bottom,VBack.Bitmap.Canvas.Handle,X,Y,$00CC0020);

      Radius:=8; if I=5 then Radius:=Bounds.Bottom div 2;

                                         

      if I=8 then begin end

      else if I<>3 then VRound(DC,0,0,Bounds.Right,Bounds.Bottom,Radius,Color,False)

      else if Color<>VSurface then begin

        Brush:=VBrush(Color); VFill(DC,Bounds,Brush); VDeleteObject(Brush);

        VRound(DC,-X,-Y,WizardForm.ClientWidth,WizardForm.ClientHeight,8,VLine,True);

      end;

      if (I=1) and not VIsMaintenance then VRound(DC,0,0,Bounds.Right,Bounds.Bottom,7,VLine,True);

      VTextColor(DC,Foreground); VTextMode(DC,1);

      PreviousFont:=VSelectObject(DC,VButtonFonts[I]);

      TextBounds:=Bounds;

      if I=3 then begin

        Pen:=VCreatePen(0,ScaleX(1),Foreground); OldPen:=VSelectObject(DC,Pen);

        VMove(DC,ScaleX(19),ScaleY(12),0); VLineTo(DC,ScaleX(27),ScaleY(20));

        VMove(DC,ScaleX(27),ScaleY(12),0); VLineTo(DC,ScaleX(19),ScaleY(20));

        VSelectObject(DC,OldPen); VDeleteObject(Pen);

      end

      else if (I=1) or (I=8) then begin

        TextBounds.Left:=ScaleX(13);

        if I=8 then TextBounds.Left:=ScaleX(2);

        VDrawText(DC,VButtons[I].Caption,-1,TextBounds,$24);

        Pen:=VCreatePen(0,ScaleX(1),Foreground); OldPen:=VSelectObject(DC,Pen);

        X:=Bounds.Right-ScaleX(22); Y:=Bounds.Bottom div 2;

        if (I=8) then Open:=VChangelogEarlier

        else if VIsMaintenance then Open:=VDetailsOpen else Open:=VExpanded;

        if Open then begin VMove(DC,X-ScaleX(4),Y+ScaleY(2),0); VLineTo(DC,X,Y-ScaleY(2)); VLineTo(DC,X+ScaleX(4),Y+ScaleY(2)); end

        else begin VMove(DC,X-ScaleX(4),Y-ScaleY(2),0); VLineTo(DC,X,Y+ScaleY(2)); VLineTo(DC,X+ScaleX(4),Y-ScaleY(2)); end;

        VSelectObject(DC,OldPen); VDeleteObject(Pen);

      end

      else if (I=4) and not VIsMaintenance then VDrawText(DC,VButtons[I].Caption,-1,TextBounds,$24)

      else if I=2 then VDrawText(DC,VButtons[I].Caption,-1,TextBounds,$24)

      else VDrawText(DC,VButtons[I].Caption,-1,TextBounds,$25);

      VSelectObject(DC,PreviousFont);

                                 

      if ((State and $10)<>0) and ((State and $200)=0) then begin

        VRound(DC,2,2,Bounds.Right-5,Bounds.Bottom-5,6,VAccent,True);

      end;

  finally

    VRestoreDC(DC,Saved);

  end;

end;

function VButtonProc(Window, Message, WParam, LParam: LongWord): Longint;

var I: Integer; DC, State, ButtonState: LongWord; Paint: TVPaint; Bounds: TVRect;

begin

  Result:=0;

  for I:=0 to 9 do if (VButtons[I]<>nil) and (Window=VButtons[I].Handle) then begin

    if Message=$0014 then begin Result:=1; exit; end;

    if (Message=$000F) or (Message=$0317) or (Message=$0318) then begin

      if Message=$000F then DC:=VBeginPaint(Window,Paint) else DC:=WParam;

      try

        Bounds.Left:=0; Bounds.Top:=0;

        Bounds.Right:=VButtons[I].Width; Bounds.Bottom:=VButtons[I].Height;

        State:=0; ButtonState:=VSend(Window,$00F2,0,0);

        if (ButtonState and 4)<>0 then State:=State or 1;

        if not VButtons[I].Enabled then State:=State or 4;

        if VGetFocus=Window then begin

          State:=State or $10;

          if (VSend(Window,$0129,0,0) and 1)<>0 then State:=State or $200;

        end;

        VPaintButton(I,DC,Bounds,State);

      finally

        if Message=$000F then VEndPaint(Window,Paint);

      end;

      exit;

    end;

    if Message=$00F4 then WParam:=(WParam and not $F) or $B;

    Result:=VCallProc(VButtonProcs[I],Window,Message,WParam,LParam);

    exit;

  end;

end;

function VCheckProc(Window, Message, WParam, LParam: LongWord): Longint;

var Check: TNewCheckBox; Index: Integer; DC, Brush, Pen, Previous: LongWord; Paint: TVPaint; Bounds: TVRect;

begin

  Index:=0; Check:=VDesktop;

  if Window=VAssociation.Handle then begin Index:=1; Check:=VAssociation; end;

  if (Message=$000F) or (Message=$0317) or (Message=$0318) then begin

    if Message=$000F then DC:=VBeginPaint(Window,Paint) else DC:=WParam;

    Bounds.Left:=0; Bounds.Top:=0; Bounds.Right:=Check.Width; Bounds.Bottom:=Check.Height;

    Brush:=VBrush(VSurface); VFill(DC,Bounds,Brush); VDeleteObject(Brush);

    VRound(DC,0,ScaleY(3),ScaleX(13),ScaleY(13),2,VField,False);

    VRound(DC,0,ScaleY(3),ScaleX(13),ScaleY(13),2,$767676,True);

    if Check.Checked then begin

      VRound(DC,0,ScaleY(5),ScaleX(14),ScaleY(14),2,VAccent,False);

      Pen:=VCreatePen(0,ScaleX(2),VOnAccent); Previous:=VSelectObject(DC,Pen);

      VMove(DC,ScaleX(3),ScaleY(10),0); VLineTo(DC,ScaleX(6),ScaleY(13)); VLineTo(DC,ScaleX(11),ScaleY(7));

      VSelectObject(DC,Previous); VDeleteObject(Pen);

    end;

    Bounds.Left:=ScaleX(22); VTextColor(DC,VMuted); VTextMode(DC,1);

    Previous:=VSelectObject(DC,VCheckFont); VDrawText(DC,Check.Caption,-1,Bounds,$24); VSelectObject(DC,Previous);

    if VGetFocus=Window then VRound(DC,0,ScaleY(2),ScaleX(14),ScaleY(15),2,VAccent,True);

    if Message=$000F then VEndPaint(Window,Paint);

    Result:=0; exit;

  end;

  Result:=VCallProc(VCheckProcs[Index],Window,Message,WParam,LParam);

end;

                                             

function VMemoWindowProc(Window, Message, WParam, LParam: LongWord): Longint;

var Delta, I, Command: Integer; Lines: Cardinal; Previous: LongWord;

begin

  if (Message=$020A) and ((WParam and 8)=0) then begin

    Delta:=(WParam shr 16) and $FFFF; if Delta>=$8000 then Delta:=Delta-$10000;

    VWheelDelta:=VWheelDelta+Delta;

    Lines:=3; VParameters($0068,0,Lines,0);

    while (VWheelDelta>=120) or (VWheelDelta<=-120) do begin

      if VWheelDelta>0 then begin Command:=0; VWheelDelta:=VWheelDelta-120; end

      else begin Command:=1; VWheelDelta:=VWheelDelta+120; end;

      if Lines=$FFFFFFFF then VSend(Window,$0115,Command+2,0)

      else for I:=1 to Lines do VSend(Window,$0115,Command,0);

    end;

    Result:=0; exit;

  end;

  if Window=VLogMemo.Handle then Previous:=VLogProc else Previous:=VLicenseProc;

  Result:=VCallProc(Previous,Window,Message,WParam,LParam);

end;

procedure VStyleChildren(Parent: TWinControl);

var I: Integer; Control: TControl;

begin

  for I:=0 to Parent.ControlCount-1 do begin

    Control:=Parent.Controls[I];

    if Control is TWinControl then VStyleChildren(TWinControl(Control));

    if Control is TNewNotebookPage then TNewNotebookPage(Control).Color:=VSurface;

    if Control is TNewStaticText then TNewStaticText(Control).Font.Color:=VText;

    if Control is TLabel then TLabel(Control).Font.Color:=VText;

    if Control is TEdit then begin TEdit(Control).Color:=VField; TEdit(Control).Font.Color:=VText; end;

    if Control is TMemo then begin TMemo(Control).Color:=VField; TMemo(Control).Font.Color:=VText; end;

    if Control is TNewCheckListBox then begin TNewCheckListBox(Control).Color:=VSurface; TNewCheckListBox(Control).Font.Color:=VText; end;

    if Control is TNewCheckBox then begin

      VSetWindowTheme(TNewCheckBox(Control).Handle,' ',' ');

      TNewCheckBox(Control).Color:=VSurface; TNewCheckBox(Control).Font.Color:=VText;

    end;

  end;

end;

procedure VApplyLicenseColor;

var Format: TVCharFormat; I: Integer;

begin

  for I:=0 to 22 do Format[I]:=0;

  Format[0]:=92; Format[1]:=$40000000; Format[5]:=VText;

  VSendCharFormat(VLicenseMemo.Handle,$0444,4,Format);

end;

procedure VApplyTheme;

var Light: Cardinal;

begin

  Light := 1;

  RegQueryDWordValue(HKCU,'Software\Microsoft\Windows\CurrentVersion\Themes\Personalize','AppsUseLightTheme',Light);

  #ifdef CodeWFSetupFixture

                                 

    if ExpandConstant('{param:VEXTHEME|}')='dark' then Light:=0;

    if ExpandConstant('{param:VEXTHEME|}')='light' then Light:=1;

  #endif

  if Light = 0 then begin

    VSurface:=$23291C; VText:=$DEE6DC; VMuted:=$96A190;

    VField:=$1E2217; VSoft:=$272D20; VLine:=$323B2C; VAccent:=$B3C88A;

    VBrand:=$2D3A24; VBrandText:=$CFDEC9; VOnAccent:=$202814;

    VAccentHover:=$C4D8A1; VAccentSoft:=$333E28; VDanger:=$8995E4;

  end else begin

    VSurface:=clWhite; VText:=$313825; VMuted:=$80887B;

    VField:=clWhite; VSoft:=$F1F5F3; VLine:=$E3EAE5; VAccent:=$6B7624;

    VBrand:=$E5EEE8; VBrandText:=$364525; VOnAccent:=clWhite;

    VAccentHover:=$58611C; VAccentSoft:=$E9F0E5; VDanger:=$535BBD;

  end;

  if VSurfaceBrush<>0 then VDeleteObject(VSurfaceBrush);

  VSurfaceBrush:=VBrush(VSurface);

  if VSoftBrush<>0 then VDeleteObject(VSoftBrush);

  VSoftBrush:=VBrush(VSoft);

  WizardForm.Color:=VSurface; WizardForm.Font.Color:=VText;

  VStyleChildren(WizardForm);

  VTitle.Font.Color:=VMuted; VSlogan.Font.Color:=VMuted;

  VName.Font.Color:=VBrandText; VInstalled.Font.Color:=VMuted; VLocation.Font.Color:=VMuted;

  VScope.Font.Color:=VMuted; VAssociationHint.Font.Color:=VMuted;

  VDescription.Font.Color:=VMuted; VProgressLabel.Font.Color:=VMuted; VPercent.Font.Color:=VMuted;

  WizardForm.DirEdit.Color:=VField; WizardForm.DirEdit.Font.Color:=VText;

  VDesktop.Color:=VSurface; VAssociation.Color:=VSurface;

  VDesktop.Font.Color:=VText; VAssociation.Font.Color:=VText;

  VLicenseMemo.Color:=VSoft; VLicenseMemo.Font.Color:=VText;

                                           

  VReleasedLabel.Font.Color:=VMuted; VLogMeta.Font.Color:=VMuted;

  VLogTitle.Font.Color:=VText; VLogMemo.Color:=VSoft; VLogMemo.Font.Color:=VText;

  VProgressPixel:=-1;

  if Light=0 then begin

    VSetWindowTheme(VLicenseMemo.Handle,'DarkMode_Explorer','');

    VSetWindowTheme(VLogMemo.Handle,'DarkMode_Explorer','');

  end else begin

    VSetWindowTheme(VLicenseMemo.Handle,'Explorer','');

    VSetWindowTheme(VLogMemo.Handle,'Explorer','');

  end;

  VApplyLicenseColor;

                                       

  VLogRenderedFor:='';

  if VLogMemo.Visible then VRenderChangelog(VInstalledVersion);

  VPaintBackground;

  if Light=0 then begin

    ExtractTemporaryFile('vex-brand-dark.bmp'); VMark.Bitmap.LoadFromFile(ExpandConstant('{tmp}\vex-brand-dark.bmp'));

  end else begin

    ExtractTemporaryFile('vex-brand-light.bmp'); VMark.Bitmap.LoadFromFile(ExpandConstant('{tmp}\vex-brand-light.bmp'));

  end;

  WizardForm.Repaint;

end;

function VWindowProc(Window, Message, WParam, LParam: LongWord): Longint;

var I, X, Y, Hover: Integer; Bounds: TVRect; Point: TVPoint; Item: TVDrawItem;

begin

  if Message=$002B then begin

    VCopyItem(Item,LParam,48);

    for I:=0 to 9 do if (VButtons[I]<>nil) and (Item.ItemWindow=VButtons[I].Handle) then begin

      VPaintButton(I,Item.DC,Item.Bounds,Item.ItemState);

      Result:=1; exit;

    end;

  end;

  if (Message=$0113) and (WParam=42) and VInitialized then begin

    VAdvanceProgress; Result:=0; exit;

  end;

  if ((Message=$0135) or (Message=$0138)) and

    ((LParam=VDesktop.Handle) or (LParam=VAssociation.Handle)) then begin

    VTextColor(WParam,VText); VBackgroundColor(WParam,VSoft);

    Result:=VSoftBrush; exit;

  end;

  if Message = $0084 then begin

    VGetRect(Window,Bounds);

    X := LParam and $FFFF; if X >= $8000 then X := X-$10000;

    Y := (LParam shr 16) and $FFFF; if Y >= $8000 then Y := Y-$10000;

    if (Y-Bounds.Top < ScaleY(38)) and (X-Bounds.Left < ScaleX(VWindowWidth-46)) then begin Result:=2; exit; end;

  end;

  if (Message=$0113) and (WParam=41) and VInitialized then begin

    Hover:=-1;

    if VCursor(Point) then for I:=0 to 9 do if VButtons[I].Visible and VButtons[I].Enabled then begin

      VGetRect(VButtons[I].Handle,Bounds);

      if (Point.X>=Bounds.Left) and (Point.X<Bounds.Right) and (Point.Y>=Bounds.Top) and (Point.Y<Bounds.Bottom) then Hover:=I;

    end;

    if Hover<>VHover then begin

      I:=VHover; VHover:=Hover;

      if I>=0 then VInvalidate(VButtons[I].Handle,0,False);

      if Hover>=0 then VInvalidate(VButtons[Hover].Handle,0,False);

    end;

  end;

  Result:=VCallProc(VPreviousProc,Window,Message,WParam,LParam);

  if (Message=$0018) and (WParam<>0) and VInitialized then VSignalUpdateReady;

  if (Message=$001A) and VInitialized then VApplyTheme;

end;

<event('InitializeWizard')>

procedure VInitialize;

var I, Pixels, Weight: Integer; Face: String; Motion: Cardinal;

begin

  if WizardSilent then exit;

  WizardForm.BorderStyle:=bsNone;

  VSetClassLong(WizardForm.Handle,-26,VGetClassLong(WizardForm.Handle,-26) or $20000);

  WizardForm.ClientWidth:=ScaleX(640); WizardForm.ClientHeight:=ScaleY(360);

  VFont(WizardForm.Font,14,False); VHover:=-1;

  VProgressFrame:=TBitmap.Create; VProgressPixel:=-1; VProgressPercent:=-1;

  Motion:=1; VParameters($1042,0,Motion,0); VProgressAnimated:=Motion<>0;

#ifdef CodeWFSetupFixture

  VProgressAnimated:=ExpandConstant('{param:VEXMOTION|on}')<>'off';

#endif

  WizardForm.Position:=poScreenCenter;

  WizardForm.MainPanel.Visible:=False; WizardForm.Bevel.Visible:=False;

  WizardForm.Bevel1.Visible:=False; WizardForm.BeveledLabel.Visible:=False;

  WizardForm.WizardBitmapImage.Visible:=False; WizardForm.WizardBitmapImage2.Visible:=False;

  VBack:=TBitmapImage.Create(WizardForm); VBack.Parent:=WizardForm; VBack.SendToBack;

  VTitle:=VLabel(23,15,420,18,12,CustomMessage('VTitle'));

  VMark:=TBitmapImage.Create(WizardForm); VMark.Parent:=WizardForm;

  VMark.Bitmap.Width:=ScaleX(54); VMark.Bitmap.Height:=ScaleY(54); VMark.Stretch:=True;

  VBounds(VMark,233,53,54,54);

  VName:=VLabel(38,117,444,38,29,'Vex'); VName.Alignment:=taCenter; VFont(VName.Font,29,True);

  VName.Font.Name:='Segoe UI Semibold'; VName.Font.Style:=[];

  VSlogan:=VLabel(38,168,444,20,13,CustomMessage('VSlogan')); VSlogan.Alignment:=taCenter;

  VStatus:=VLabel(88,215,344,26,17,''); VStatus.Alignment:=taCenter; VFont(VStatus.Font,17,True);

  VDescription:=VLabel(60,250,400,40,12,''); VDescription.Alignment:=taCenter; VDescription.WordWrap:=True;

  VInstalled:=VLabel(209,29,402,18,12,CustomMessage('VInstalled'));

  VLocation:=VLabel(222,130,376,48,13,''); VLocation.WordWrap:=True;

  VReleasedLabel:=VLabel(400,63,114,18,12,''); VReleasedLabel.Alignment:=taRightJustify;

  VLog:=VButton(514,58,94,28,CustomMessage('VChangelog'),@VToggleChangelog);

  VLogTitle:=VLabel(656,14,90,18,13,CustomMessage('VChangelogHeading')); VFont(VLogTitle.Font,13,True);

  VLogMeta:=VLabel(748,17,196,18,11,''); VFont(VLogMeta.Font,11,False);

  VLogMemo:=TRichEditViewer.Create(WizardForm); VLogMemo.Parent:=WizardForm;

  VLogMemo.ReadOnly:=True; VLogMemo.ScrollBars:=ssVertical; VLogMemo.BorderStyle:=bsNone; VLogMemo.WordWrap:=True;

  VFont(VLogMemo.Font,12,False);

  VLogProc:=VSetLong(VLogMemo.Handle,-4,CreateCallback(@VMemoWindowProc));

  VLogMemo.Visible:=False;

  VLogMore:=VButton(656,320,288,24,CustomMessage('VChangelogEarlier'),@VToggleEarlier);

  VLogMore.Visible:=False;

  VCustom:=VButton(156,262,208,30,CustomMessage('VCustom'),@VToggle);

  VLicense:=VButton(360,323,128,24,CustomMessage('VLicense'),@VShowLicense);

  VWebsite:=VButton(28,323,170,25,'CodeWF · {#AppVersion}',@VVisitWebsite);

  VClose:=VButton(472,8,32,32,'×',@VExit); VClose.Hint:=CustomMessage('VClose'); VClose.ShowHint:=True;

  VPathLabel:=VLabel(54,322,412,18,12,CustomMessage('VLocation'));

  VScope:=VLabel(54,393,412,17,11,CustomMessage('VScope'));

  WizardForm.DirEdit.Parent:=WizardForm; VBounds(WizardForm.DirEdit,65,356,314,20);

  WizardForm.DirEdit.BorderStyle:=bsNone;

  VFont(WizardForm.DirEdit.Font,14,False);

  WizardForm.DirBrowseButton.Parent:=WizardForm; VBounds(WizardForm.DirBrowseButton,397,346,69,37);

  VDesktop:=TNewCheckBox.Create(WizardForm); VDesktop.Parent:=WizardForm;

  VDesktop.Caption:=CustomMessage('VDesktop'); VBounds(VDesktop,54,423,412,20); VFont(VDesktop.Font,12,False);

  VDesktop.Checked:=True;

  VAssociation:=TNewCheckBox.Create(WizardForm); VAssociation.Parent:=WizardForm;

  VAssociation.Caption:=CustomMessage('VAssociation'); VBounds(VAssociation,54,454,412,20); VFont(VAssociation.Font,12,False);

  VAssociation.Checked:=True;

  VAssociationHint:=VLabel(76,477,390,17,11,CustomMessage('VAssociationHint'));

  VProgressLabel:=VLabel(88,262,260,18,12,CustomMessage('VProgress'));

  VPercent:=VLabel(348,262,84,18,12,'0%'); VPercent.Alignment:=taRightJustify;

  VProgressBar:=TBitmapImage.Create(WizardForm); VProgressBar.Parent:=WizardForm; VBounds(VProgressBar,88,288,344,5);

  VModalTitle:=VLabel(31,80,458,29,19,CustomMessage('VLicenseTitle')); VFont(VModalTitle.Font,19,True);

  VLicenseMemo:=TRichEditViewer.Create(WizardForm); VLicenseMemo.Parent:=WizardForm;

  VLicenseMemo.ReadOnly:=True; VLicenseMemo.ScrollBars:=ssVertical; VLicenseMemo.BorderStyle:=bsNone; VLicenseMemo.WordWrap:=True;

  VFont(VLicenseMemo.Font,11,False); VLicenseMemo.Font.Name:='Consolas';

  VLicenseProc:=VSetLong(VLicenseMemo.Handle,-4,CreateCallback(@VMemoWindowProc));

  VModalBack:=VButton(389,358,100,40,CustomMessage('VBack'),@VDismissLicense);

  VButtons[0]:=WizardForm.NextButton; VButtons[1]:=VCustom; VButtons[2]:=VLicense;

  VButtons[3]:=VClose; VButtons[4]:=VWebsite; VButtons[5]:=VLog;

  VButtons[6]:=WizardForm.CancelButton; VButtons[7]:=WizardForm.DirBrowseButton;

  VButtons[8]:=VLogMore; VButtons[9]:=VModalBack;

  VPreviousProc:=VSetLong(WizardForm.Handle,-4,CreateCallback(@VWindowProc));

  for I:=0 to 9 do begin

    VFont(VButtons[I].Font,13,False);

    VButtons[I].Cursor:=crHand;

    Pixels:=13; Weight:=400; Face:='Segoe UI';

    if I=0 then begin Weight:=600; Face:='Segoe UI Semibold'; end;

    if ActiveLanguage='chinesesimplified' then Face:='Microsoft YaHei UI';

    if I=7 then Pixels:=14;

    if (I=2) or (I=5) or (I=8) then Pixels:=12;

    if I=3 then Pixels:=20;

    VButtonFonts[I]:=VCreateFont(-ScaleY(Pixels),0,0,0,Weight,0,0,0,1,0,0,5,0,Face);

    VSetLong(VButtons[I].Handle,-16,(VGetLong(VButtons[I].Handle,-16) and not $F) or $B);

    VButtonProcs[I]:=VSetLong(VButtons[I].Handle,-4,CreateCallback(@VButtonProc));

  end;

  VFont(WizardForm.NextButton.Font,13,True); VFont(VCustom.Font,12,False);

  VFont(VWebsite.Font,11,False); VFont(VLicense.Font,11,False); VFont(VClose.Font,20,False);

  VFont(WizardForm.DirBrowseButton.Font,12,False);

  WizardForm.DirBrowseButton.Caption:=CustomMessage('VBrowse');

  Face:='Segoe UI'; if ActiveLanguage='chinesesimplified' then Face:='Microsoft YaHei UI';

  VCheckFont:=VCreateFont(-ScaleY(14),0,0,0,400,0,0,0,1,0,0,5,0,Face);

  VCheckProcs[0]:=VSetLong(VDesktop.Handle,-4,CreateCallback(@VCheckProc));

  VCheckProcs[1]:=VSetLong(VAssociation.Handle,-4,CreateCallback(@VCheckProc));

  if CWMPage<>nil then CWMPage.CheckListBox.OnClickCheck:=@VMaintenanceSelection;

  VInitialized:=True; VApplyTheme; VLayout;

  VSetTimer(WizardForm.Handle,41,60,0);

end;

<event('ShouldSkipPage')>

function VSkip(PageID: Integer): Boolean;

var Tasks: String;

begin

                                        

  if VInitialized and (PageID=wpSelectTasks) then begin

    if VDesktop.Checked then Tasks:='desktopicon' else Tasks:='!desktopicon';

    if VAssociation.Checked then Tasks:=Tasks+',markdownassociation'

    else Tasks:=Tasks+',!markdownassociation';

    WizardSelectTasks(Tasks);

  end;

  Result := (PageID=wpLicense) or (PageID=wpSelectDir) or (PageID=wpSelectTasks) or ((PageID=wpWelcome) and (CWMPage<>nil));

end;

<event('NextButtonClick')>

function VNext(PageID: Integer): Boolean;

var Path, WindowsPath: String;

begin

  Result:=True;

  if VIsMaintenance then VRepairing:=(CWMPage.SelectedValueIndex=0) and (CWMRepairPath<>'');

  if WizardSilent or (PageID<>wpWelcome) then exit;

  Path:=CWMNormalizePath(VTrimText(WizardForm.DirEdit.Text));

  WindowsPath:=Lowercase(AddBackslash(ExpandConstant('{win}')));

  if (Path='') or (Pos(WindowsPath,Lowercase(AddBackslash(Path)))=1) then begin

    VExpanded:=True; VLayout;

    MsgBox(CustomMessage('VPathError'),mbError,MB_OK);

    WizardForm.ActiveControl:=WizardForm.DirEdit; Result:=False; exit;

  end;

  WizardForm.DirEdit.Text:=Path;

end;

<event('CurPageChanged')>

procedure VPageChanged(PageID: Integer);

begin

  if WizardSilent then exit;

  if PageID<>wpInstalling then VKillTimer(WizardForm.Handle,42);

  if (CWMPage<>nil) and (PageID=CWMPage.ID) then CWMMaintenancePageChanged(PageID);

  VLayout;

end;

<event('CurInstallProgressChanged')>

procedure VProgressChanged(Current, Maximum: Integer);

var Target: Integer;

begin

  if VInitialized and (Maximum>0) then begin

    Target:=VProgressRatio(Current,10000,Maximum);

    if Target<0 then Target:=0;

    if Target>10000 then Target:=10000;

    if Target<>VProgressTarget then begin

      VProgressTarget:=Target; VProgressFrom:=VProgressShown; VProgressStarted:=VTickCount;

      if VProgressTarget<>VProgressShown then begin

        if VProgressAnimated then VSetTimer(WizardForm.Handle,42,16,0)

        else VAdvanceProgress;

      end;

    end;

    if (WizardForm.CurPageID=wpInstalling) and (VClose.Enabled<>WizardForm.CancelButton.Enabled) then

      VClose.Enabled:=WizardForm.CancelButton.Enabled;

  end;

end;

<event('DeinitializeSetup')>

procedure VRelease;

var I: Integer;

begin

  if not VInitialized then exit;

  VInitialized:=False;

  VKillTimer(WizardForm.Handle,41);

  VKillTimer(WizardForm.Handle,42);

  if VPreviousProc<>0 then VSetLong(WizardForm.Handle,-4,VPreviousProc);

  for I:=0 to 9 do if VButtonProcs[I]<>0 then begin

    if VIsWindow(VButtons[I].Handle) then VSetLong(VButtons[I].Handle,-4,VButtonProcs[I]);

    if VButtonFonts[I]<>0 then VDeleteObject(VButtonFonts[I]);

  end;

  if VSurfaceBrush<>0 then VDeleteObject(VSurfaceBrush);

  if VSoftBrush<>0 then VDeleteObject(VSoftBrush);

  if VCheckProcs[0]<>0 then VSetLong(VDesktop.Handle,-4,VCheckProcs[0]);

  if VCheckProcs[1]<>0 then VSetLong(VAssociation.Handle,-4,VCheckProcs[1]);

  if VCheckFont<>0 then VDeleteObject(VCheckFont);

  if VLicenseProc<>0 then VSetLong(VLicenseMemo.Handle,-4,VLicenseProc);

  if VLogProc<>0 then VSetLong(VLogMemo.Handle,-4,VLogProc);

  if VProgressFrame<>nil then VProgressFrame.Free;

  if VDrawingToken<>0 then begin VDrawingShutdown(VDrawingToken); VDrawingToken:=0; end;

end;

<event('InitializeUninstallProgressForm')>

procedure VUninstallInitialize;

begin

  if UninstallSilent then exit;

                                    

  UninstallProgressForm.Caption:=CustomMessage('VUninstalling');

  UninstallProgressForm.PageNameLabel.Caption:=CustomMessage('VUninstalling');

  UninstallProgressForm.PageDescriptionLabel.Caption:=CustomMessage('VSlogan');

end;
