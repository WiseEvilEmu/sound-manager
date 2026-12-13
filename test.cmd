@echo off
cd /d "%~dp0"
set "compiler=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%compiler%" /nologo /main:Simulation /out:Simulation.exe Simulation.cs MasterControls.cs Mixer.cs || exit /b 1
Simulation.exe || exit /b 1
"%compiler%" /nologo /main:SliderTest /out:SliderTest.exe Audio.cs Master.cs MasterControls.cs Routing.cs Activity.cs Mixer.cs SliderTest.cs || exit /b 1
SliderTest.exe || exit /b 1
"%compiler%" /nologo /main:Test /out:Smoke.exe Audio.cs Master.cs MasterControls.cs Routing.cs Activity.cs Mixer.cs Smoke.cs || exit /b 1
Smoke.exe
