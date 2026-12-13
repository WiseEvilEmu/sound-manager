@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /out:SoundManager.exe Audio.cs Master.cs MasterControls.cs Routing.cs Activity.cs Graph.cs Groups.cs GraphPresets.cs Patchbay.cs Streams.cs Loopback.cs MultiOutput.cs Mixer.cs
