#!/usr/bin/env bash
set -e
cd "H:/Core/自启动管理器"
FW="C:/Windows/Microsoft.NET/Framework64/v4.0.30319"
CSC="C:/Program Files/dotnet/sdk/8.0.421/Roslyn/bincore/csc.dll"
D="$LOCALAPPDATA/Temp/qdprobe"
mkdir -p "$D"
dotnet "$CSC" -nologo -nostdlib+ -target:exe -langversion:7.3 -codepage:65001 -platform:anycpu \
  -out:"$D/Probe.exe" -main:QiDian.Probe \
  -resource:src/UI/MainWindow.xaml,MainWindow.xaml \
  -r:"$FW/mscorlib.dll" -r:"$FW/System.dll" -r:"$FW/System.Core.dll" -r:"$FW/System.Xml.dll" \
  -r:"$FW/System.Drawing.dll" -r:"$FW/System.Xaml.dll" -r:"$FW/System.Web.Extensions.dll" \
  -r:"$FW/System.Windows.Forms.dll" -r:"$FW/WPF/WindowsBase.dll" -r:"$FW/WPF/PresentationCore.dll" \
  -r:"$FW/WPF/PresentationFramework.dll" \
  src/Core/*.cs src/UI/*.cs src/Tools/*.cs src/Program.cs _probe/DlgProbe.cs
echo "PROBE OK"
cd "$D" && ./Probe.exe
echo "PROBE EXIT=$?"
cp "$D"/dlg_*.png "H:/Core/自启动管理器/_probe/" 2>/dev/null || true
ls -l "$D"/dlg_*.png 2>/dev/null | tail -8