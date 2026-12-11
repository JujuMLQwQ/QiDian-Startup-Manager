import subprocess, sys
p = subprocess.run(["schtasks","/query","/fo","CSV","/nh"], capture_output=True)
out = p.stdout.decode("gbk", "replace")
err = p.stderr.decode("gbk", "replace")
print("exit", p.returncode)
print("stdout_len", len(out), "lines", out.count("\n"))
print("stderr", err[:500])
print("---- first 800 ----")
print(out[:800])
print("---- non-microsoft count ----")
lines = [l for l in out.splitlines() if l.strip()]
print("total_lines", len(lines))
nonms = [l for l in lines if "\\Microsoft\\" not in l]
print("non_ms", len(nonms))
for l in nonms[:5]:
    print(l[:160])
