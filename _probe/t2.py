import subprocess
def run(cmd):
    p = subprocess.run(cmd, capture_output=True, shell=False)
    o = p.stdout.decode("mbcs", "replace")
    e = p.stderr.decode("mbcs", "replace")
    return p.returncode, o, e

for cmd in [
    ["C:\\Windows\\System32\\schtasks.exe", "/query"],
    ["C:\\Windows\\System32\\schtasks.exe", "/query", "/fo", "LIST"],
    ["C:\\Windows\\System32\\cmd.exe", "/c", "schtasks /query"],
    ["C:\\Windows\\System32\\whoami.exe"],
]:
    rc, o, e = run(cmd)
    print("CMD", cmd, "-> rc", rc, "out_len", len(o))
    print("  err:", e.strip()[:200])
    print("  out:", o.strip()[:300].replace(chr(10), " | "))
    print()
