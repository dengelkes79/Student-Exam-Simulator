[Setup]
AppId=StudentExamSimulator
AppMutex=StudentExamSimulator.Running
AppName=Student Exam Simulator
AppVersion={#AppVersion}
AppPublisher=Daniel Engelkes
DefaultDirName={localappdata}\Programs\Student Exam Simulator
DefaultGroupName=Student Exam Simulator
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\Student Exam Simulator.exe
PrivilegesRequired=lowest
MinVersion=10.0.22000
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename=Student-Exam-Simulator-v{#AppVersion}-win-x64-setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Student Exam Simulator"; Filename: "{app}\Student Exam Simulator.exe"; WorkingDir: "{app}"
Name: "{group}\Walkthrough sample folder"; Filename: "{app}\Samples"

[UninstallDelete]
; WebView2 can create its data folder beside the executable after setup completes.
Type: filesandordirs; Name: "{app}\Student Exam Simulator.exe.WebView2"
Type: dirifempty; Name: "{app}"