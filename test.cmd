@echo off
cd /d "%~dp0"
set "compiler=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%compiler%" /nologo /codepage:65001 /main:Simulation /out:Simulation.exe Simulation.cs MasterControls.cs Mixer.cs || exit /b 1
Simulation.exe || exit /b 1
"%compiler%" /nologo /codepage:65001 /main:SliderTest /out:SliderTest.exe Audio.cs Master.cs MasterControls.cs Routing.cs Activity.cs Graph.cs Groups.cs GraphPresets.cs Patchbay.cs Streams.cs Loopback.cs MultiOutput.cs Mixer.cs SliderTest.cs || exit /b 1
SliderTest.exe || exit /b 1
"%compiler%" /nologo /codepage:65001 /main:MirrorTest /out:MirrorTest.exe Audio.cs Master.cs MasterControls.cs Routing.cs Activity.cs Graph.cs Groups.cs GraphPresets.cs Patchbay.cs Streams.cs Loopback.cs MultiOutput.cs Mixer.cs MirrorTest.cs || exit /b 1
MirrorTest.exe || exit /b 1
"%compiler%" /nologo /codepage:65001 /main:Test /out:Smoke.exe Audio.cs Master.cs MasterControls.cs Routing.cs Activity.cs Graph.cs Groups.cs GraphPresets.cs Patchbay.cs Streams.cs Loopback.cs MultiOutput.cs Mixer.cs Smoke.cs GroupTest.cs || exit /b 1
Smoke.exe
