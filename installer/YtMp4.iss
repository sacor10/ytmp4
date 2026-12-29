; YtMp4 setup wizard (Inno Setup 6.1+).
; Build:  ISCC.exe /DAppVersion=1.2 /DSourceDir=..\dist\app installer\YtMp4.iss

#ifndef AppVersion
  #define AppVersion "1.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\app"
#endif

[Setup]
AppId={{6F3B2C1A-9D4E-4E7B-8A51-2C7D0F9B4E11}
AppName=YtMp4
AppVersion={#AppVersion}
AppPublisher=sacor10
AppPublisherURL=https://sacor.xyz/ytmp4
AppSupportURL=https://sacor.xyz/ytmp4
DefaultDirName={autopf}\YtMp4
DefaultGroupName=YtMp4
DisableProgramGroupPage=yes
; Per-user install by default (no admin prompt); user can choose "all users".
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\dist
OutputBaseFilename=YtMp4-Setup
SetupIconFile=..\YtMp4\Resources\app.ico
UninstallDisplayIcon={app}\YtMp4.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"
Name: "downloadtools"; Description: "Download yt-dlp, FFmpeg and Deno now (~100 MB, makes first launch instant)"; GroupDescription: "Setup:"
; Opt-in only: changing antivirus settings silently is malware-like behaviour.
Name: "defender"; Description: "Add a Windows Defender exclusion for YtMp4 (asks for administrator permission)"; GroupDescription: "Setup:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\YtMp4"; Filename: "{app}\YtMp4.exe"
Name: "{group}\Uninstall YtMp4"; Filename: "{uninstallexe}"
Name: "{autodesktop}\YtMp4"; Filename: "{app}\YtMp4.exe"; Tasks: desktopicon

[Run]
Filename: "powershell.exe"; \
  Parameters: "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command ""Add-MpPreference -ExclusionPath '{app}','{localappdata}\YtMp4'"""; \
  Verb: "runas"; Flags: shellexec runhidden waituntilterminated; \
  StatusMsg: "Adding Windows Defender exclusion..."; Tasks: defender
Filename: "{app}\YtMp4.exe"; Description: "Launch YtMp4"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\YtMp4\tools"

[Code]
const
  YtDlpUrl  = 'https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe';
  FfmpegUrl = 'https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-lgpl-shared.zip';
  DenoUrl   = 'https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip';

var
  DownloadPage: TDownloadWizardPage;
  ToolsDownloaded: Boolean;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage('Downloading tools', 'Fetching yt-dlp, FFmpeg and Deno...', nil);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpReady) and WizardIsTaskSelected('downloadtools') then
  begin
    DownloadPage.Clear;
    DownloadPage.Add(YtDlpUrl, 'yt-dlp.exe', '');
    DownloadPage.Add(FfmpegUrl, 'ffmpeg.zip', '');
    DownloadPage.Add(DenoUrl, 'deno.zip', '');
    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
        ToolsDownloaded := True;
      except
        // Not fatal: the app downloads anything missing on first run.
        if not DownloadPage.AbortedByUser then
          SuppressibleMsgBox('Could not download the tools now (' + GetExceptionMessage +
            '). YtMp4 will download them automatically on first launch.', mbInformation, MB_OK, IDOK);
      end;
    finally
      DownloadPage.Hide;
    end;
  end;
end;

procedure InstallTools;
var
  Tools, Script: String;
  Code: Integer;
begin
  Tools := ExpandConstant('{localappdata}\YtMp4\tools');
  ForceDirectories(Tools);
  CopyFile(ExpandConstant('{tmp}\yt-dlp.exe'), Tools + '\yt-dlp.exe', False);
  Script :=
    '$ErrorActionPreference=''Stop'';' +
    '$t=''' + Tools + ''';$s=''' + ExpandConstant('{tmp}') + ''';' +
    'Expand-Archive \"$s\ffmpeg.zip\" \"$s\ff\" -Force;' +
    '$bin=Get-ChildItem \"$s\ff\" -Recurse -Directory -Filter bin | Select-Object -First 1;' +
    'Copy-Item \"$($bin.FullName)\ffmpeg.exe\",\"$($bin.FullName)\*.dll\" $t -Force;' +
    'Expand-Archive \"$s\deno.zip\" $t -Force';
  WizardForm.StatusLabel.Caption := 'Installing yt-dlp, FFmpeg and Deno...';
  Exec('powershell.exe', '-NoProfile -ExecutionPolicy Bypass -Command "' + Script + '"',
    '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and ToolsDownloaded then
    InstallTools;
end;
