#!/usr/bin/env bash
set -e
cd "H:/Core/自启动管理器"
FW="C:/Windows/Microsoft.NET/Framework64/v4.0.30319"
CSC="C:/Program Files/dotnet/sdk/8.0.421/Roslyn/bincore/csc.dll"
OUT="${1:-_probe/qidian.exe}"
shift || true
# 产物先落到工作区外的同盘目录，再 mv 进来。
# 直接在工作区里生成的可执行文件会继承沙箱的 Low 完整性标签，启动后写不了 %APPDATA%，自检会假失败。
STAGE="H:/Core/_out"
mkdir -p "$STAGE"
TMPOUT="$STAGE/stage-$$-$(basename "$OUT")"
dotnet "$CSC" -nologo -nostdlib+ -target:winexe -langversion:7.3 -codepage:65001 -platform:anycpu \
  -out:"$TMPOUT" \
  -win32manifest:src/app.manifest \
  -win32icon:build/icon-1.2.3.ico \
  -resource:src/UI/MainWindow.xaml,MainWindow.xaml -resource:_assets/avatar.png,avatar.png \
  -resource:build/icon-1.2.3.ico,app.ico \
  -r:"$FW/mscorlib.dll" -r:"$FW/System.dll" -r:"$FW/System.Core.dll" -r:"$FW/System.Xml.dll" \
  -r:"$FW/System.Drawing.dll" -r:"$FW/System.Xaml.dll" -r:"$FW/System.Web.Extensions.dll" \
  -r:"$FW/System.Windows.Forms.dll" -r:"$FW/WPF/WindowsBase.dll" -r:"$FW/WPF/PresentationCore.dll" \
  -r:"$FW/WPF/PresentationFramework.dll" \
  src/Core/*.cs src/UI/*.cs src/Tools/*.cs src/Program.cs
mkdir -p "$(dirname "$OUT")"
rm -f "$OUT"
mv "$TMPOUT" "$OUT"
echo "BUILD OK -> $OUT"
