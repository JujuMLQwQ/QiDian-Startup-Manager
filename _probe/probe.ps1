$ErrorActionPreference = 'Stop'
[Environment]::UserName
try { New-Item -Path (Join-Path $env:APPDATA 'ps_probe.txt') -ItemType File -Force | Out-Null; 'PS_WRITE_OK' } catch { 'PS_FAIL: ' + $_.Exception.Message }
try { Set-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'QiDianProbePS' -Value 'x'; 'PS_REG_OK'; Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'QiDianProbePS' } catch { 'PS_REG_FAIL: ' + $_.Exception.Message }
$id = [System.Security.Principal.WindowsIdentity]::GetCurrent()
'Token: ' + $id.Name + ' / ' + $id.ImpersonationLevel
