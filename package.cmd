@echo off
setlocal
cd /d "%~dp0"
if not defined ISCC set "ISCC=ISCC.exe"
call build.cmd || exit /b 1
"%ISCC%" SoundManager.iss
