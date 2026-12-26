@echo off
setlocal
cd /d "%~dp0"
if exist "%USERPROFILE%\.cargo\bin\cargo.exe" set "PATH=%USERPROFILE%\.cargo\bin;%PATH%"
where cargo.exe >nul 2>nul
if errorlevel 1 (
  echo Installez Rust stable avec rustup et les outils C++ de Visual Studio.
  echo Consultez LIRE-MOI.md pour les liens officiels.
  pause
  exit /b 1
)
echo Verification des connecteurs et compilation de S-view pour Windows...
cargo test && cargo build --release
if errorlevel 1 (
  echo Echec. Consultez les messages ci-dessus.
  pause
  exit /b 1
)
copy /y "target\release\s-view.exe" "S-view.exe" >nul
if errorlevel 1 (
  echo Fermez l'application puis relancez la compilation.
  pause
  exit /b 1
)
echo S-view.exe est pret.
start "" "%~dp0S-view.exe"
