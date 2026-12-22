@echo off
rem Builds b0r3d Flying Cups with the C# compiler that comes with Windows (.NET Framework 4).
rem Nothing to install. Run "build.cmd test" to build and run the tests too.
rem Double-clicked, the window stays open at the end so the result can be read.
rem Keep this file plain ASCII with CRLF line endings, or cmd misreads it.
setlocal
cd /d "%~dp0"
call :build %1
set "RC=%ERRORLEVEL%"
if "%~1"=="" echo %cmdcmdline% | "%WINDIR%\System32\find.exe" /i "%~nx0" >nul && pause
exit /b %RC%

:build
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo Can't find the C# compiler that comes with Windows ^(.NET Framework 4^).
    exit /b 1
)

rem A running b0r3dFlyingCups.scr can't be replaced: say so plainly instead of a compiler error.
if exist bin\b0r3dFlyingCups.scr (
    2>nul (>>bin\b0r3dFlyingCups.scr call ) || (
        echo b0r3dFlyingCups.scr is currently running or locked. Close it first and try again.
        exit /b 1
    )
)

rem The build stamp: the commit GitHub builds from (its first 7 characters), or "dev" for a
rem build made anywhere else.
set "BUILD=dev"
if defined FLYINGCUPS_BUILD set "BUILD=%FLYINGCUPS_BUILD:~0,7%"
if not exist bin\obj mkdir bin\obj
> bin\obj\BuildInfo.cs echo namespace FlyingCups { static class BuildInfo { public const string Commit = "%BUILD%"; } }

rem /codepage:65001 reads the source as UTF-8, /unsafe lets the drawing loops write pixels directly
set "OPTS=/nologo /debug- /unsafe /codepage:65001 /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll"
set "RES=/resource:assets\cupfull.png,FlyingCups.cupfull.png /resource:assets\cup.ico,FlyingCups.cup.ico /resource:assets\ruckus.jpg,FlyingCups.ruckus.jpg"

"%CSC%" %OPTS% %RES% /optimize+ /target:winexe /win32icon:assets\cup.ico /win32manifest:assets\FlyingCups.manifest /out:bin\b0r3dFlyingCups.scr src\*.cs bin\obj\BuildInfo.cs
if errorlevel 1 exit /b 1

"%CSC%" %OPTS% %RES% /target:exe /win32manifest:assets\FlyingCups.manifest /main:FlyingCups.Tests.TestMain /out:bin\FlyingCupsTests.exe src\*.cs bin\obj\BuildInfo.cs tests\*.cs
if errorlevel 1 exit /b 1

echo Built bin\b0r3dFlyingCups.scr, build %BUILD%
if /i "%~1"=="test" bin\FlyingCupsTests.exe
exit /b %ERRORLEVEL%
