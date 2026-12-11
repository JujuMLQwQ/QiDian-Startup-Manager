#!/usr/bin/env bash
set -e
cd "H:/Core/自启动管理器"
FW="C:/Windows/Microsoft.NET/Framework64/v4.0.30319"
CSC="C:/Program Files/dotnet/sdk/8.0.421/Roslyn/bincore/csc.dll"
OUT="${1:-$LOCALAPPDATA/Temp/qdicon/MakeIcon.exe}"
mkdir -p "$(dirname "$OUT")"
dotnet "$CSC" -nologo -nostdlib+ -target:exe -langversion:7.3 -codepage:65001 -platform:anycpu \
  -main:QiDian.MakeIcon -out:"$OUT" \
  -r:"$FW/mscorlib.dll" -r:"$FW/System.dll" -r:"$FW/System.Core.dll" \
  -r:"$FW/WPF/WindowsBase.dll" -r:"$FW/WPF/PresentationCore.dll" -r:"$FW/WPF/PresentationFramework.dll" \
  src/UI/Logo.cs _probe/MakeIcon.cs
echo "MAKEICON OK -> $OUT"
