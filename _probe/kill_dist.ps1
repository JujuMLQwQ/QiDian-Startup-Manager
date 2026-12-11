$p = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -ne $null -and ($_.Path -like '*\dist\*' -or $_.Path -like '*qdport*') }
if ($p -eq $null) { "NO-PROC" } else { $p | ForEach-Object { "KILL " + $_.Id + " " + $_.Path; Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue } }
