@echo off
setlocal
cd /d "%~dp0"
set "options=%*"
if "%~1"=="" set "options=/target:winexe /out:SoundManager.exe"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 %options% /win32icon:SoundManager.ico Tray.cs Audio.cs Master.cs Routing.cs Activity.cs Graph.cs AppVisibility.cs Groups.cs GraphPresets.cs Patchbay.cs Streams.cs Loopback.cs MultiOutput.cs Defaults.cs SessionWatch.cs Mixer.cs
