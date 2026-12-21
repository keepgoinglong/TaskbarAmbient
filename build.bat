@echo off
rem Build TaskbarAmbient.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
setlocal
set "ROOT=%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [ERROR] csc.exe not found - .NET Framework 4.x is required.
    exit /b 1
)
"%CSC%" /nologo /target:winexe /optimize+ /out:"%ROOT%TaskbarAmbient.exe" /reference:System.Windows.Forms.dll,System.Drawing.dll "%ROOT%src\TaskbarAmbient.cs"
if errorlevel 1 exit /b 1
echo Build OK: %ROOT%TaskbarAmbient.exe