Set sh = CreateObject("WScript.Shell")
startup = sh.SpecialFolders("Startup")
exe = sh.ExpandEnvironmentStrings("%LOCALAPPDATA%") & "\PSListener\PSListener.exe"
Set lnk = sh.CreateShortcut(startup & "\PSListener.lnk")
lnk.TargetPath = exe
lnk.WorkingDirectory = sh.ExpandEnvironmentStrings("%LOCALAPPDATA%") & "\PSListener"
lnk.WindowStyle = 7
lnk.Description = "Predator/Turbo hotkey listener"
lnk.Save
WScript.Echo startup & "\PSListener.lnk"
