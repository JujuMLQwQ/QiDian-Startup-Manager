$ErrorActionPreference='Continue'
$n = 'QuarkUpdaterTaskUser1.0.0.21{AF1CA9A3-2D5C-4B62-9EB0-F792C9EB17F2}'
schtasks /query /tn $n /xml ONE
Write-Output '--- name list dupes ---'
schtasks /query /fo CSV /nh | ForEach-Object { ($_ -split ',')[0] } | Group-Object | Where-Object Count -gt 1 | Select-Object -First 8 Name,Count | Format-Table -AutoSize