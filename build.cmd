@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /out:SoundManager.exe Audio.cs Master.cs MasterControls.cs Routing.cs Activity.cs Mixer.cs
