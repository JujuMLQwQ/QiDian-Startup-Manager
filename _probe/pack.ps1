$ErrorActionPreference = 'Stop'
$root = 'H:\Core\自启动管理器'
$src = Join-Path $root 'dist\启点启动管理器-便携版'
$stage = Join-Path $root 'dist\_stage\启点启动管理器-便携版'
$zip = Join-Path $root 'dist\启点启动管理器-便携版-v1.3.7.zip'
Remove-Item -Recurse -Force (Join-Path $root 'dist\_stage') -ErrorAction SilentlyContinue
Remove-Item -Recurse -Force (Join-Path $src 'QiDianData') -ErrorAction SilentlyContinue
Get-ChildItem (Join-Path $src 'old*') -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
Get-Process | Where-Object { $_.Path -like ($src + '\*') } | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300
Copy-Item (Join-Path $root 'build\启点启动管理器.exe') (Join-Path $src '启点启动管理器.exe') -Force
Get-ChildItem (Join-Path $root 'dist\启点启动管理器-便携版-v*.zip') -ErrorAction SilentlyContinue | Where-Object { $_.Name -ne '启点启动管理器-便携版-v1.3.7.zip' } | Remove-Item -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $stage | Out-Null
Copy-Item (Join-Path $src '启点启动管理器.exe') $stage
Copy-Item (Join-Path $src '使用说明.txt') $stage
New-Item -ItemType File -Force -Path (Join-Path $stage 'QiDian.portable') | Out-Null
Remove-Item -Force $zip -ErrorAction SilentlyContinue
Compress-Archive -Path $stage -DestinationPath $zip -CompressionLevel Optimal
Write-Output ('ZIP ' + (Get-Item $zip).Length)