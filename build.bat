@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo [ERROR] .NET Framework 4.x x64 csc.exe not found at %CSC%
    pause
    exit /b 1
)
"%CSC%" /nologo /platform:x64 /target:winexe /optimize+ /win32icon:"%~dp0app.ico" /out:"%~dp0ClevoKeyboardStudio.exe" "%~dp0Hardware.cs" "%~dp0StudioControls.cs" "%~dp0Program.cs"
if %ERRORLEVEL% NEQ 0 (
    echo [ERROR] Build failed.
    pause
    exit /b %ERRORLEVEL%
)
echo Built ClevoKeyboardStudio.exe successfully!
