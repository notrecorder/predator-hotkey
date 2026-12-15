@echo off
setlocal
set ROOT=%~dp0..
set PF=C:\Program Files\PredatorHotkey
set LD=%LOCALAPPDATA%\PSListener

if not exist "%ROOT%\build\PSListener.exe" (echo run build\build.cmd first & exit /b 1)

echo [1/6] PatchAgent -> Program Files (hardened ACL)
mkdir "%PF%" 2>nul
copy /y "%ROOT%\build\PatchAgent.exe" "%PF%\PatchAgent.exe" >nul
icacls "%PF%" /inheritance:r /grant *S-1-5-18:(OI)(CI)F /grant *S-1-5-32-544:(OI)(CI)F >nul

echo [2/6] PSListener -> LocalAppData
mkdir "%LD%" 2>nul
copy /y "%ROOT%\build\PSListener.exe" "%LD%\PSListener.exe" >nul

echo [3/6] startup shortcut
cscript //nologo "%ROOT%\install\shortcut.vbs"

echo [4/6] scheduled task PSQAPatch (ONLOGON, SYSTEM)
schtasks /Create /TN PSQAPatch /TR "\"%PF%\PatchAgent.exe\"" /SC ONLOGON /RU SYSTEM /RL HIGHEST /F

echo [5/6] first patch
"%PF%\PatchAgent.exe"
type "C:\ProgramData\PSListener\patch.log"

echo [6/6] start listener
start "" "%LD%\PSListener.exe"
echo done
