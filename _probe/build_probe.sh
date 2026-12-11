#!/usr/bin/env bash
set -e
cd "H:/Core/自启动管理器"
FW="C:/Windows/Microsoft.NET/Framework64/v4.0.30319"
CSC="C:/Program Files/dotnet/sdk/8.0.421/Roslyn/bincore/csc.dll"
OUT="${1:-$LOCALAPPDATA/Temp/qdpage/PageProbe.exe}"
mkdir -p "$(dirname "$OUT")"
dotnet "$CSC" -nologo -nostdlib+ -target:exe -langversion:7.3 -codepage:65001 -platform:anycpu \
  -main:QiDian.PageProbe -out:"$OUT" \
  -win32manifest:src/app.manifest \
  -resource:src/UI/MainWindow.xaml,MainWindow.xaml -resource:_assets/avatar.png,avatar.png \
  -resource:build/icon-1.2.3.ico,app.ico \
  -r:"$FW/mscorlib.dll" -r:"$FW/System.dll" -r:"$FW/System.Core.dll" -r:"$FW/System.Xml.dll" \
  -r:"$FW/System.Drawing.dll" -r:"$FW/System.Xaml.dll" -r:"$FW/System.Web.Extensions.dll" \
  -r:"$FW/System.Windows.Forms.dll" -r:"$FW/WPF/WindowsBase.dll" -r:"$FW/WPF/PresentationCore.dll" \
  -r:"$FW/WPF/PresentationFramework.dll" \
  src/Core/*.cs src/UI/*.cs src/Tools/*.cs src/Program.cs _probe/PageProbe.cs
echo "PROBE OK -> $OUT"
