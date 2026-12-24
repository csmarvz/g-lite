@echo off
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist build mkdir build
set RES=
for %%f in (models\*.json) do call set "RES=%%RES%% /resource:%%f,%%~nxf"
rem Compiles the self-test and runs it, without touching G-Lite. test.cmd --only g815,headset runs every check but only those traces.
"%CSC%" /nologo /optimize /target:exe /nowarn:649 /main:SelfTest /out:build\selftest.exe %RES% /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.ServiceProcess.dll SelfTest.cs Traces.cs @sources.rsp || (echo The self-test didn't compile & exit /b 1)
build\selftest.exe %*
