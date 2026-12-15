@echo off
setlocal
set ROOT=%~dp0..
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" (echo csc.exe not found & exit /b 1)
if not exist "%ROOT%\build" mkdir "%ROOT%\build"
"%CSC%" /nologo /target:winexe /platform:x64 /out:"%ROOT%\build\PSListener.exe" "%ROOT%\src\PSListener.cs" || exit /b 1
"%CSC%" /nologo /target:exe /platform:x64 /out:"%ROOT%\build\PatchAgent.exe" "%ROOT%\src\PatchAgent.cs" || exit /b 1
echo built:
dir /b "%ROOT%\build"
