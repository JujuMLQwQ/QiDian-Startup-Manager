$hits = @()
foreach ($p in Get-Process) {
  try { foreach ($m in $p.Modules) { if ($m.FileName -like '*old.tmp*' -or $m.FileName -like '*启点启动管理器.exe*') { $hits += ($p.Id.ToString() + ' ' + $p.ProcessName + ' -> ' + $m.FileName) } } } catch { }
}
if ($hits.Count -eq 0) { Write-Output 'NO-MODULE-HOLDER' } else { $hits }