Add-Type -AssemblyName System.IO.Compression.FileSystem
$dir = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\dist'))
$p = Get-ChildItem (Join-Path $dir '*.zip') | Sort-Object LastWriteTime | Select-Object -Last 1
'PATH=' + $p.FullName
'BYTES=' + $p.Length
$zip = [IO.Compression.ZipFile]::OpenRead($p.FullName)
$zip.Entries | ForEach-Object { '  ' + $_.FullName + '  ' + $_.Length }
$zip.Dispose()
