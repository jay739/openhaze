@echo off
rem Builds and runs the tests with the C# compiler built into Windows, the same
rem one build.bat uses. Exits 1 if any check fails.
setlocal
cd /d "%~dp0"

set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo Could not find the .NET Framework C# compiler on this machine.
    echo Enable ".NET Framework 4.8" in "Turn Windows features on or off".
    exit /b 1
)

"%CSC%" /nologo /target:exe /out:tests\UpdateCheckerTests.exe ^
    /r:System.dll /r:System.Runtime.Serialization.dll ^
    UpdateChecker.cs tests\UpdateCheckerTests.cs
if errorlevel 1 exit /b 1

tests\UpdateCheckerTests.exe
if errorlevel 1 exit /b 1

"%CSC%" /nologo /target:exe /out:tests\RemoteCommandTests.exe ^
    RemoteCommand.cs tests\RemoteCommandTests.cs
if errorlevel 1 exit /b 1

tests\RemoteCommandTests.exe
if errorlevel 1 exit /b 1

"%CSC%" /nologo /target:exe /out:tests\SettingsFileTests.exe ^
    /r:System.Core.dll SettingsFile.cs tests\SettingsFileTests.cs
if errorlevel 1 exit /b 1

tests\SettingsFileTests.exe
exit /b %errorlevel%
