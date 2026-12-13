#!/usr/bin/env bash
# 重建页面探针：把 src 与 MainWindow.xaml 一起编进探针自己（改完源码必须先跑这个）
set -e
cd "$(dirname "$0")/.."

FW="${QI_FW:-C:/Windows/Microsoft.NET/Framework64/v4.0.30319}"
if [ ! -d "$FW/WPF" ]; then
  for d in "C:/Program Files (x86)/Reference Assemblies/Microsoft/Framework/.NETFramework"/v4.*; do
    [ -d "$d/WPF" ] && FW="$d"
  done
fi
CSC="${QI_CSC:-}"
if [ -z "$CSC" ]; then
  for c in "/c/Program Files/dotnet/sdk"/*/Roslyn/bincore/csc.dll \
           "C:/Program Files/dotnet/sdk"/*/Roslyn/bincore/csc.dll; do
    [ -f "$c" ] && CSC="$c"
  done
fi
if [ -z "$CSC" ]; then
  echo "找不到 Roslyn 的 csc.dll，请用 QI_CSC 指定" >&2
  exit 1
fi
OUT="${1:-$LOCALAPPDATA/Temp/qdpage/PageProbe.exe}"
mkdir -p "$(dirname "$OUT")"
dotnet "$CSC" -nologo -nostdlib+ -target:exe -langversion:7.3 -codepage:65001 -platform:anycpu \
  -main:QiDian.PageProbe -out:"$OUT" \
  -resource:src/UI/MainWindow.xaml,MainWindow.xaml -resource:_assets/avatar.png,avatar.png \
  -resource:_assets/reward.png,reward.png -resource:docs/使用说明.txt,Manual.txt -resource:docs/使用说明.en.txt,Manual.en.txt \
  -resource:docs/使用说明.ja.txt,Manual.ja.txt -resource:docs/使用说明.ko.txt,Manual.ko.txt \
  -resource:docs/使用说明.ru.txt,Manual.ru.txt -resource:docs/使用说明.de.txt,Manual.de.txt \
  -resource:build/icon-1.2.3.ico,app.ico \
  -r:"$FW/mscorlib.dll" -r:"$FW/System.dll" -r:"$FW/System.Core.dll" -r:"$FW/System.Xml.dll" \
  -r:"$FW/System.Drawing.dll" -r:"$FW/System.Xaml.dll" -r:"$FW/System.Web.Extensions.dll" \
  -r:"$FW/System.Windows.Forms.dll" -r:"$FW/WPF/WindowsBase.dll" -r:"$FW/WPF/PresentationCore.dll" \
  -r:"$FW/WPF/PresentationFramework.dll" \
  src/Core/*.cs src/UI/*.cs src/Tools/*.cs src/Program.cs _probe/PageProbe.cs
echo "PROBE OK -> $OUT"
