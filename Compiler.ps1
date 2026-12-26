$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$argsC=@('/nologo','/platform:x64','/optimize+','/codepage:65001','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Xml.Linq.dll','/r:System.Web.Extensions.dll','/r:System.Net.Http.dll')
New-Item -ItemType Directory -Force -Path native | Out-Null
& $csc @argsC /target:winexe /out:native\S-view.exe /win32icon:icon.ico /win32manifest:app.manifest /resource:Linux.txt,Linux.txt /resource:Demarrage.txt,Guide.txt SView.cs MainWindow.cs Dashboard.cs ScaledForm.cs Settings.cs Pages.cs Controls.cs Lock.cs Pdf.cs Cloud.cs Terminal.cs Vt.cs Pty.cs Vault.cs Updates.cs Network.cs Ssh.cs
if($LASTEXITCODE -ne 0){throw 'Compilation impossible'}
& $csc @argsC /target:exe /r:native\S-view.exe /out:native\OfflineTests.exe OfflineTests.cs
if($LASTEXITCODE -ne 0){throw 'Tests réseau'}
& $csc @argsC /target:exe /r:native\S-view.exe /out:native\WindowTest.exe WindowTest.cs
if($LASTEXITCODE -ne 0){throw 'Tests fenêtre'}
& .\native\OfflineTests.exe
if($LASTEXITCODE -ne 0){throw 'Connecteurs'}
& .\native\WindowTest.exe
if($LASTEXITCODE -ne 0){throw 'Fenêtre'}

$iscc=Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'
if(-not (Test-Path -LiteralPath $iscc)) {
  $found=Get-Command ISCC.exe -ErrorAction SilentlyContinue
  if($found){$iscc=$found.Source}
}
if(Test-Path -LiteralPath $iscc) {
  & $iscc /Qp Windows.iss
  if($LASTEXITCODE -ne 0){throw 'Création du Setup impossible'}
} else {throw 'Inno Setup 6 et sa traduction française sont nécessaires pour produire le Setup.'}
& $csc @argsC /target:exe /r:native\S-view.exe /out:native\UpdateTests.exe UpdateTests.cs
if($LASTEXITCODE -ne 0){throw 'Compilation des tests de mise à jour'}
& .\native\UpdateTests.exe .\native\S-view-Setup-x64.exe
if($LASTEXITCODE -ne 0){throw 'Tests de mise à jour'}
