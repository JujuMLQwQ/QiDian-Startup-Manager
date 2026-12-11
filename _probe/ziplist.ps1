$zips = Get-ChildItem 'H:\Core' -Directory | ForEach-Object { Get-ChildItem (Join-Path $_.FullName 'dist') -Filter '*.zip' -ErrorAction SilentlyContinue }
$zip = ($zips | Sort-Object LastWriteTime | Select-Object -Last 1)
Write-Output ('ZIPFILE ' + $zip.Name + ' ' + $zip.Length)
Add-Type -AssemblyName System.IO.Compression.FileSystem
$z = [IO.Compression.ZipFile]::OpenRead($zip.FullName)
foreach ($e in $z.Entries) { Write-Output ($e.FullName + ' ' + $e.Length) }
$z.Dispose()