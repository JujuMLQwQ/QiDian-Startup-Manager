$ErrorActionPreference='SilentlyContinue'
Get-Process | Where-Object { $_.ProcessName -match '启点|qd|app-test|setup' } | ForEach-Object { "{0} | {1} | {2}" -f $_.Id, $_.ProcessName, $_.Path }
