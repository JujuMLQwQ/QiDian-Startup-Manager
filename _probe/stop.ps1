$all = Get-Process | Where-Object { $_.ProcessName -like '*启点*' -or $_.ProcessName -like '*QiDian*' }
foreach ($x in $all) { Write-Output ('RUN ' + $x.Id + ' ' + $x.ProcessName) }
if (-not $all) { Write-Output 'NO-NAMED' }