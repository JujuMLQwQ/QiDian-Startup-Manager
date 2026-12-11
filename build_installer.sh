#!/usr/bin/env bash
# 构建安装版：先编主程序，再把主程序作为资源打包进安装器
set -e
cd "$(dirname "$0")"
APP="${1:-build/启点启动管理器.exe}"
OUT="${2:-build/启点启动管理器-安装版.exe}"
FW="C:/Windows/Microsoft.NET/Framework64/v4.0.30319"
CSC="C:/Program Files/dotnet/sdk/8.0.421/Roslyn/bincore/csc.dll"

bash build.sh "$APP"

dotnet "$CSC" -nologo -nostdlib+ -target:winexe -langversion:7.3 -codepage:65001 -platform:anycpu \
  -out:"$OUT" -win32icon:build/icon-1.2.3.ico -win32manifest:src/app.manifest \
  -resource:"$APP",QiDianApp.exe \
  -r:"$FW/mscorlib.dll" -r:"$FW/System.dll" -r:"$FW/System.Core.dll" -r:"$FW/System.Drawing.dll" -r:"$FW/System.Windows.Forms.dll" \
  src/Setup/Installer.cs

echo "SETUP OK -> $OUT"
