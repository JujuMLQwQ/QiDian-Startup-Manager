Get-Process | Where-Object { $_.Path -like '*QiDian*' -or $_.Path -like '*启点*' } | ForEach-Object { "{0} {1} {2}" -f $_.Id, $_.StartTime.ToString('HH:mm:ss'), $_.Path }
Get-Process | Where-Object { $_.MainWindowTitle -like '*启点*' } | ForEach-Object { "WIN {0} {1} {2}" -f $_.Id, $_.StartTime.ToString('HH:mm:ss'), $_.MainWindowTitle }
