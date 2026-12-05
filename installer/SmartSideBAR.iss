; SmartSideBAR Inno Setup 安装脚本 (Avalonia 主线)
; 产物目录: CI publish 输出 artifacts/app（可复现, 不依赖本地产物）
; 版本号单一事实源: Directory.Build.props <Version>。
;   发版由 CI 用 ISCC /DAppVersion=x.y.z 注入 (值从 Directory.Build.props 提取),
;   下面的 #define 仅作本地手工编译的兜底默认值 —— 发版不再手改任何版本字面量。
; 编译: "C:\Program Files\Inno Setup 7\ISCC.exe" /DAppVersion=x.y.z installer\SmartSideBAR.iss
; AppId 与 v1.3 一致 —— 已装 v1.3 的机器安装本包即原地升级

#define AppName "SmartSideBAR"
#ifndef AppVersion
  #define AppVersion "1.8.1"
#endif
; 架构注入 (P1-6): CI 对 arm64 构建传 /DAppArch=arm64 /DArchAllowed=arm64 /DAppSrcDir=..\artifacts\app-arm64
; 默认 x64, 产物名带架构记号 (SmartSideBAR-vX.Y.Z-x64-Setup.exe), winget/应用内更新按记号选包
#ifndef AppArch
  #define AppArch "x64"
#endif
#ifndef ArchAllowed
  #define ArchAllowed "x64compatible"
#endif
#ifndef AppSrcDir
  #define AppSrcDir "..\artifacts\app"
#endif
; 发行者署名: 个人/社区项目, 不冒用任何厂商名义 (2026-11 审计修正)。
; "希沃/Seewo" 仅为兼容性描述, 本项目与视源股份无隶属或授权关系。
#define AppPublisher "ClassTechStar & Contributors"
#define AppExe "SmartSideBAR.Avalonia.exe"
#define SetupIconFile "..\build\icon.ico"

[Setup]
AppId={{6F3A9C21-7B4E-4D8A-9C13-2E5F81B0D7AA}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={localappdata}\Programs\smartsidebar
DefaultGroupName={#AppName}
OutputDir=..\dist
OutputBaseFilename=SmartSideBAR-v{#AppVersion}-{#AppArch}-Setup
SetupIconFile={#SetupIconFile}
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/max
SolidCompression=yes
PrivilegesRequired=lowest
DisableWelcomePage=no
DisableDirPage=no
DisableProgramGroupPage=yes
DisableReadyPage=no
WizardStyle=modern
; 录屏走 Windows.Graphics.Capture, 需 Win10 1803+ (17763)
MinVersion=10.0.17763
; 不允许在非目标架构上误装 (x64 包放行 x64compatible, arm64 包只放行 arm64)
ArchitecturesAllowed={#ArchAllowed}
ArchitecturesInstallIn64BitMode={#ArchAllowed}
VersionInfoVersion={#AppVersion}.0
VersionInfoCompany={#AppPublisher}
VersionInfoCopyright=Apache-2.0
VersionInfoProductVersion={#AppVersion}.0
VersionInfoProductName={#AppName}

[Messages]
WelcomeLabel2=这将安装 [name/ver] 到你的电脑。%n%n1.8.1：设置窗与侧栏面板全面 MVVM 化、主题资源化、插件动作契约、策略层属主校验、拖拽/墨迹/打印机轮询等性能修复。%n%n建议先卸载旧版本再继续。

[Files]
Source: "{#AppSrcDir}\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\卸载 {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务:"
; 自启独立成任务: 不绑在 desktopicon 上, 且与应用内
; 「开机自启动」开关 (.NET Registry Run, 值带 /silent) 互相覆盖。
Name: "autostart"; Description: "开机自动启动 {#AppName}"; GroupDescription: "附加任务:"; Flags: unchecked

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#AppName}"; ValueData: """{app}\{#AppExe}"" /silent"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#AppExe}"; Description: "启动 {#AppName}"; Flags: nowait postinstall

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Code]
{ 应用内设置页也能写同一个 Run 值; 用户取消勾选自启时安装器不该在卸载前留下它。 }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', '{#AppName}');
end;

{ P0-A: 策略层 ACL。ProgramData 默认对 Users 可写，普通账户改 JSON 即可解除课堂管控。
  仅管理员安装时收紧目录权限（Administrators 完全控制 / Users 只读），幂等；
  非管理员安装跳过，届时运行时属主校验会把该层判为不受信策略。 }
procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
  PolicyDir: String;
begin
  if CurStep <> ssPostInstall then exit;
  if not IsAdmin then exit;

  PolicyDir := ExpandConstant('{commonappdata}\SmartSideBAR');
  ForceDirectories(PolicyDir);
  Exec(ExpandConstant('{sys}\icacls.exe'),
    '"' + PolicyDir + '" /inheritance:r' +
    ' /grant:r *S-1-5-32-544:(OI)(CI)F' +
    ' /grant:r *S-1-5-32-545:(OI)(CI)RX',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;
