@echo off
setlocal
set ROOT=%~dp0..
set PF=C:\Program Files\PredatorHotkey
set LD=%LOCALAPPDATA%\PSListener
set DO_PATCH=0
if /i "%~1"=="/patch" set DO_PATCH=1

if not exist "%ROOT%\build\PSListener.exe" (echo run build\build.cmd first & exit /b 1)

echo [1/5] PSListener -> LocalAppData
mkdir "%LD%" 2>nul
copy /y "%ROOT%\build\PSListener.exe" "%LD%\PSListener.exe" >nul
copy /y "%ROOT%\config\config.ini" "%LD%\config.ini" >nul

echo [2/5] startup shortcut
cscript //nologo "%ROOT%\install\shortcut.vbs"

echo [3/5] start listener
start "" "%LD%\PSListener.exe"

if "%DO_PATCH%"=="0" goto :done

echo [4/5] PatchAgent -> Program Files (hardened ACL)
mkdir "%PF%" 2>nul
copy /y "%ROOT%\build\PatchAgent.exe" "%PF%\PatchAgent.exe" >nul
icacls "%PF%" /inheritance:r /grant *S-1-5-18:(OI)(CI)F /grant *S-1-5-32-544:(OI)(CI)F >nul

echo [5/5] task PSQAPatch + first patch
schtasks /Create /TN PSQAPatch /TR "\"%PF%\PatchAgent.exe\"" /SC ONLOGON /RU SYSTEM /RL HIGHEST /F
"%PF%\PatchAgent.exe"
type "C:\ProgramData\PSListener\patch.log"

:done
echo done (patch=%DO_PATCH%)
