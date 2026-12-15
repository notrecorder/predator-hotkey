@echo off
setlocal
set PF=C:\Program Files\PredatorHotkey

echo [1/4] delete task
schtasks /Delete /TN PSQAPatch /F

echo [2/4] delete startup shortcut
del "%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\PSListener.lnk" 2>nul

echo [3/4] stop listener
taskkill /IM PSListener.exe /F 2>nul

echo [4/4] remove files
rmdir /s /q "%LOCALAPPDATA%\PSListener" 2>nul
rmdir /s /q "%PF%" 2>nul

echo.
echo Agent restore (needs original backup):
echo   "%PF%\PatchAgent.exe" --restore "C:\path\to\AcerQAAgent.exe.orig"
echo   (run as admin; service stop/wait/start is handled)
