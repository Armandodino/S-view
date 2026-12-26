#define Product "S-view"
#define Version "1.3.0"
[Setup]
AppId={{2C62E877-0A0F-4104-8816-93F11ACF72B9}
AppName={#Product}
AppPublisher=Armando ANZAN
AppPublisherURL=https://github.com/Armandodino/S-view
AppUpdatesURL=https://github.com/Armandodino/S-view/releases
AppVersion={#Version}
AppVerName=S-view {#Version}
AppMutex={code:RunningApp}
DefaultDirName={localappdata}\Programs\S-view
DefaultGroupName=S-view
DisableProgramGroupPage=yes
AllowNoIcons=yes
DisableWelcomePage=no
DisableDirPage=auto
DisableReadyPage=no
WizardStyle=modern
SetupIconFile=icon.ico
UninstallDisplayIcon={app}\S-view.exe
UninstallDisplayName=S-view
PrivilegesRequired=lowest
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
MinVersion=10.0
Compression=lzma2
SolidCompression=yes
OutputDir=native
OutputBaseFilename=S-view-Setup-x64
VersionInfoVersion={#Version}.0
VersionInfoDescription=Installation de S-view
VersionInfoProductName=S-view
VersionInfoCompany=Armando ANZAN
VersionInfoCopyright=© 2026 Armando ANZAN
UsePreviousAppDir=yes
UsePreviousTasks=yes
ChangesAssociations=no
CloseApplications=no
RestartApplications=no
Uninstallable=not Portable
CreateUninstallRegKey=not Portable
[Languages]
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
[Messages]
WelcomeLabel1=Installation de S-view
WelcomeLabel2=Suivez vos abonnements, vos serveurs Linux et vos sauvegardes WebDAV.%n%nQuittez S-view depuis son icône près de l’horloge avant de continuer. Le registre existant est conservé. Aucun identifiant de service ne sera demandé.
FinishedHeadingLabel=S-view est installé
FinishedLabel=Cliquez sur « Terminer » pour démarrer. Dans S-view, ouvrez « Aide » pour consulter le guide et « Mises à jour » pour configurer les prochaines installations.
[Tasks]
Name: "desktopicon"; Description: "Créer un raccourci sur le Bureau"; GroupDescription: "Raccourcis"; Check: not Portable
[Files]
Source: "native\S-view.exe"; DestDir: "{app}"; Flags: replacesameversion
Source: "Demarrage.txt"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{userstartup}\S-view"; Filename: "{app}\S-view.exe"; Parameters: "--background"; WorkingDir: "{app}"; Check: not Portable
Name: "{userprograms}\S-view"; Filename: "{app}\S-view.exe"; WorkingDir: "{app}"; Check: not Portable
Name: "{userdesktop}\S-view"; Filename: "{app}\S-view.exe"; WorkingDir: "{app}"; Tasks: desktopicon; Check: not Portable
[Run]
Filename: "{app}\S-view.exe"; Description: "Lancer S-view"; Flags: nowait postinstall skipifsilent; Check: not Portable
Filename: "{app}\S-view.exe"; Flags: nowait skipifnotsilent; Check: Reopen
[Code]
function Reopen: Boolean;
begin
  Result := ExpandConstant('{param:RELANCE|0}') = '1';
end;

function Portable: Boolean;
begin
  Result := ExpandConstant('{param:PORTABLE|0}') = '1';
end;


function RunningApp(Param: String): String;
begin
  Result := 'Local\SView.Wpf.Production.01';
  if (not IsUninstaller) and Portable and (Pos('\native\verification-', ExpandConstant('{param:DIR|}')) > 0) then
    Result := 'Local\SView.Isolated.Portable.Test';
end;
