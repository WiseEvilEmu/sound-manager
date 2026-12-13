@echo off
setlocal
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /main:Simulation /out:Simulation.exe Simulation.cs Mixer.cs || exit /b 1
Simulation.exe || exit /b 1
for %%T in (SliderTest MirrorTest SessionTest) do (
 call build.cmd /main:%%T /out:%%T.exe %%T.cs || exit /b 1
 %%T.exe || exit /b 1
)
call build.cmd /main:Test /out:Smoke.exe Smoke.cs GroupTest.cs || exit /b 1
Smoke.exe
