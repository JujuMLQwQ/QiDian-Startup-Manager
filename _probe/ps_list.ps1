Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -like 'setup*' -or $_.ProcessName -like '*卸载*' -or $_.Path -like '*qdsetup*' -or $_.Path -like '*qdinst*' } | ForEach-Object { "PROC " + $_.Id + " " + $_.ProcessName + " " + $_.Path }
"---"
if (Test-Path "$env:LOCALAPPDATA\Temp\qdinst22") { Get-ChildItem "$env:LOCALAPPDATA\Temp\qdinst22" | ForEach-Object { "FILE " + $_.Name } } else { "NO-DIR" }
