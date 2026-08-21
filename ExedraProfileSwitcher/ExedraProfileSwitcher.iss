#define MyAppName "Exedra Profile Switcher"
#define MyAppVersion "0.1.0-alpha"
#define MyAppVersionNumeric "0.1.0.0"
#define MyAppPublisher "EmiiBytee"
#define MyAppURL "https://github.com/EmiiBytee"
#define MyAppExeName "ExedraProfileSwitcher.exe"

[Setup]
; Keep this AppId unchanged in future releases so upgrades replace the same installation.
AppId={{BA439A93-0FB9-4B66-8DB3-7D7C53EAFCB4}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}

DefaultDirName={autopf}\Exedra Profile Switcher
DefaultGroupName=Exedra Profile Switcher
DisableProgramGroupPage=yes

OutputDir=installer\output
OutputBaseFilename=ExedraProfileSwitcher-v0.1.0-alpha-Setup
SetupIconFile=Assets\ExedraProfileSwitcher.ico
UninstallDisplayIcon={app}\{#MyAppExeName}

ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin

WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes

CloseApplications=yes
RestartApplications=no
AppMutex=Local\ExedraProfileSwitcher.SingleInstance

SetupLogging=yes
UsePreviousAppDir=yes

VersionInfoVersion={#MyAppVersionNumeric}
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription={#MyAppName} Installer
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersionNumeric}
VersionInfoCopyright=Copyright (C) 2026 {#MyAppPublisher}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
; Copy everything produced by dotnet publish.
Source: "publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

; Embedded only for the installer's information page; it is not copied to Program Files.
Source: "installer\ExedraProfileSwitcher_NOTICE.txt"; Flags: dontcopy

[Icons]
Name: "{group}\Exedra Profile Switcher"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\Exedra Profile Switcher"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch Exedra Profile Switcher"; Flags: nowait postinstall skipifsilent

[Code]
var
  InfoPage: TWizardPage;
  InfoMemo: TNewMemo;
  UnderstandCheckBox: TNewCheckBox;

procedure InitializeWizard;
var
  NoticePath: String;
begin
  InfoPage :=
    CreateCustomPage(
      wpWelcome,
      'Before you continue',
      'How Exedra Profile Switcher works, safety notes, and credits'
    );

  InfoMemo := TNewMemo.Create(InfoPage);
  InfoMemo.Parent := InfoPage.Surface;
  InfoMemo.Left := 0;
  InfoMemo.Top := 0;
  InfoMemo.Width := InfoPage.SurfaceWidth;
  InfoMemo.Height := InfoPage.SurfaceHeight - ScaleY(62);
  InfoMemo.ReadOnly := True;
  InfoMemo.ScrollBars := ssVertical;
  InfoMemo.WordWrap := True;
  InfoMemo.TabStop := True;

  ExtractTemporaryFile('ExedraProfileSwitcher_NOTICE.txt');
  NoticePath := ExpandConstant('{tmp}\ExedraProfileSwitcher_NOTICE.txt');
  InfoMemo.Lines.LoadFromFile(NoticePath);

  UnderstandCheckBox := TNewCheckBox.Create(InfoPage);
  UnderstandCheckBox.Parent := InfoPage.Surface;
  UnderstandCheckBox.Left := 0;
  UnderstandCheckBox.Top := InfoMemo.Top + InfoMemo.Height + ScaleY(12);
  UnderstandCheckBox.Width := InfoPage.SurfaceWidth;
  UnderstandCheckBox.Height := ScaleY(42);
  UnderstandCheckBox.Caption :=
    'I have read and understand how the program works and the safety notes.';
  UnderstandCheckBox.Checked := False;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;

  if (InfoPage <> nil) and (CurPageID = InfoPage.ID) then
  begin
    if not UnderstandCheckBox.Checked then
    begin
      MsgBox(
        'Please confirm that you have read and understood the information before continuing.',
        mbInformation,
        MB_OK
      );
      Result := False;
    end;
  end;
end;
