import subprocess
def run(cmd, t=25):
    try:
        p = subprocess.run(cmd, capture_output=True, timeout=t)
        return p.returncode, p.stdout.decode("mbcs","replace"), p.stderr.decode("mbcs","replace")
    except Exception as ex:
        return -1, "", str(ex)

tests = [
  ["C:\\Windows\\System32\\WindowsPowerShell\\v1.0\\powershell.exe","-NoProfile","-Command","(Get-ScheduledTask).Count"],
  ["C:\\Windows\\System32\\sc.exe","query","Schedule"],
  ["C:\\Windows\\System32\\reg.exe","query","HKLM\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Schedule\\TaskCache\\Tree","/s"],
]
for c in tests:
    rc,o,e = run(c)
    print("CMD", c[0].split(chr(92))[-1], c[-1][:50], "rc",rc,"olen",len(o))
    print("  err:", e.strip()[:300].replace(chr(10)," | "))
    print("  out:", o.strip()[:400].replace(chr(10)," | "))
    print()
