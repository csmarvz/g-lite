@echo off
setlocal
cd /d "%~dp0"
set STARTED=%TIME%
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set OUT=%LOCALAPPDATA%\GLite
if not exist build mkdir build
if not exist "%OUT%" mkdir "%OUT%"
set RES=
for %%f in (models\*.json) do call set "RES=%%RES%% /resource:%%f,%%~nxf"
set REFS=%RES% /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.ServiceProcess.dll
rem The full build, before a push or a release. While developing, build-fast.cmd (the same without the self-test).
echo [1/4] Compiling and running the self-test (test.cmd): checks and traces, and writing build\GLite.ico
call .\test.cmd build\GLite.ico || (echo Build failed: the self-test failed & exit /b 1)
rem Compiled in build\new first: G-Lite may be running from build\GLite.exe, and it's only stopped once this worked.
rem Same name as the result, since csc writes it as the exe's Original filename.
if not exist build\new mkdir build\new
echo [2/4] Compiling G-Lite (build\new\GLite.exe)
"%CSC%" /nologo /optimize /target:winexe /nowarn:649 /win32icon:build\GLite.ico /out:build\new\GLite.exe %REFS% @sources.rsp || (echo Build failed: G-Lite didn't compile & exit /b 1)
tasklist /fi "imagename eq GLite.exe" 2>nul | find /i "GLite.exe" >nul
if errorlevel 1 (
    echo [3/4] G-Lite isn't running
) else (
    echo [3/4] Stopping the running G-Lite
    taskkill /im GLite.exe /f >nul 2>&1
    ping -n 2 127.0.0.1 >nul
)
echo [4/4] Installing as build\GLite.exe and in %OUT%
move /y build\new\GLite.exe build\GLite.exe >nul || (echo Build failed: couldn't replace build\GLite.exe & exit /b 1)
copy /y build\GLite.exe "%OUT%\" >nul || (echo Build failed: couldn't copy GLite.exe & exit /b 1)
for %%f in ("%OUT%\GLite.exe") do echo Done: %%~ff, %%~zf bytes (started %STARTED%, finished %TIME%). G-Lite isn't restarted.
