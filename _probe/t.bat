@echo off
schtasks /create /tn "QiDian Probe Temp" /tr "\"C:\Users\Public\x.exe\" --minimized" /sc onlogon /rl HIGHEST /f
echo EXIT=%ERRORLEVEL%
