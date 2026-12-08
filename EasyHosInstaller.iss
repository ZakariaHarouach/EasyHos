; EasyHos Windows Installer Script (Inno Setup 6)

#define MyAppName "EasyHos"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Zakaria Harouach"
#define MyAppExeName "EasyHos.exe"

[Setup]
SetupIconFile=.\app.ico
AppId={{8F4C2A19-7E3B-4D8A-9C12-5B6E0A4F8D21}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=.\installer_output
OutputBaseFilename=EasyHos_Setup_v{#MyAppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
; Automatically broadcasts WM_SETTINGCHANGE so Windows picks up new Environment Variables immediately
ChangesEnvironment=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: ".\publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
var
  CredPage: TInputQueryWizardPage;

procedure InitializeWizard;
begin
  { Custom wizard page right after destination folder selection }
  CredPage := CreateInputQueryPage(
    wpSelectDir,
    'EasyHos Administrator Credentials',
    'Set your sign-in username and password',
    'Enter the username and password required to unlock EasyHos. ' +
    'Your password is salted and hashed (SHA-256) before being saved to your Windows Environment Variables.'
  );

  CredPage.Add('Username:', False);
  CredPage.Add('Password:', True);
  CredPage.Add('Confirm Password:', True);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  UserVal, PassVal, ConfirmVal: String;
begin
  Result := True;

  if CurPageID = CredPage.ID then
  begin
    UserVal := Trim(CredPage.Values[0]);
    PassVal := CredPage.Values[1];
    ConfirmVal := CredPage.Values[2];

    if UserVal = '' then
    begin
      MsgBox('Please enter a username.', mbError, MB_OK);
      Result := False;
      Exit;
    end;

    if PassVal = '' then
    begin
      MsgBox('Please enter a password.', mbError, MB_OK);
      Result := False;
      Exit;
    end;

    if Length(PassVal) < 6 then
    begin
      MsgBox('For security, please choose a password that is at least 6 characters long.', mbError, MB_OK);
      Result := False;
      Exit;
    end;

    if PassVal <> ConfirmVal then
    begin
      MsgBox('Password and Confirm Password do not match.', mbError, MB_OK);
      Result := False;
      Exit;
    end;
  end;
end;

function GenerateSaltedSha256Hash(const PlainPassword: String): String;
var
  Salt, Payload, HexDigest: String;
begin
  Salt := GetDateTimeString('yyyymmddhhnnss', #0, #0) + IntToStr(Random(99999999)) + IntToStr(Random(99999999));
  Payload := Salt + ':' + PlainPassword;
  HexDigest := Lowercase(GetSHA256OfString(Utf8Encode(Payload)));
  Result := 'sha256:' + Salt + ':' + HexDigest;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  CleanUser, HashedPass: String;
begin
  if CurStep = ssPostInstall then
  begin
    CleanUser := Trim(CredPage.Values[0]);
    HashedPass := GenerateSaltedSha256Hash(CredPage.Values[1]);

    if not RegWriteStringValue(HKEY_CURRENT_USER, 'Environment', 'DEPLOYER_USERNAME', CleanUser) then
      MsgBox('Warning: Could not write DEPLOYER_USERNAME to Environment Variables.', mbError, MB_OK);

    if not RegWriteStringValue(HKEY_CURRENT_USER, 'Environment', 'DEPLOYER_PASSWORD', HashedPass) then
      MsgBox('Warning: Could not write DEPLOYER_PASSWORD to Environment Variables.', mbError, MB_OK);
  end;
end;