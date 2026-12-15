import subprocess
r=subprocess.run(["cmd","/c",r"C:\LLM-Workspace\predator-hotkey\build\build.cmd"],capture_output=True)
print("rc",r.returncode)
print(r.stdout.decode('cp949','ignore'))
print(r.stderr.decode('cp949','ignore')[:800])
import os
for f in ["PSListener.exe","PatchAgent.exe"]:
    p=os.path.join(r"C:\LLM-Workspace\predator-hotkey\build",f)
    print(f, os.path.exists(p), os.path.getsize(p) if os.path.exists(p) else 0)
