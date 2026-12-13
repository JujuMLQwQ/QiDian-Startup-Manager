#!/usr/bin/env bash
# 编译启点：本地与 GitHub Actions 共用这一份（路径自动探测，别再写死目录）
set -e
cd "$(dirname "$0")"

FW="${QI_FW:-C:/Windows/Microsoft.NET/Framework64/v4.0.30319}"
# WPF 的引用程序集不一定跟运行时同目录，缺了就退到 Reference Assemblies
if [ ! -d "$FW/WPF" ]; then
  for d in "C:/Program Files (x86)/Reference Assemblies/Microsoft/Framework/.NETFramework"/v4.*; do
    [ -d "$d/WPF" ] && FW="$d"
  done
fi

# csc.dll 的父目录带上 SDK 版本号（8.0.421 / 9.0.latest…），按目录扫一遍取最新的
CSC="${QI_CSC:-}"
if [ -z "$CSC" ]; then
  for c in "/c/Program Files/dotnet/sdk"/*/Roslyn/bincore/csc.dll \
           "C:/Program Files/dotnet/sdk"/*/Roslyn/bincore/csc.dll; do
    [ -f "$c" ] && CSC="$c"
  done
fi
if [ -z "$CSC" ]; then
  echo "找不到 Roslyn 的 csc.dll，请用 QI_CSC 指定，或装一份 .NET SDK" >&2
  exit 1
fi

OUT="${1:-_probe/qidian.exe}"
shift || true
# 产物先落到工作区外的同盘目录，再 mv 进来。
# 直接在工作区里生成的可执行文件会继承沙箱的 Low 完整性标签，启动后写不了 %APPDATA%，自检会假失败。
STAGE="${QI_STAGE:-H:/Core/_out}"
if ! mkdir -p "$STAGE" 2>/dev/null; then STAGE="$(mktemp -d)"; fi
# 图标：本地 build/ 里那份是构建产物（不入库），CI 取源码后只能拿到入库的 _probe/icon-new.ico
ICON="build/icon-1.2.3.ico"
[ -f "$ICON" ] || ICON="_probe/icon-new.ico"
if [ ! -f "$ICON" ]; then
  echo "找不到图标文件（build/icon-1.2.3.ico 或 _probe/icon-new.ico）" >&2
  exit 1
fi

TMPOUT="$STAGE/stage-$$-$(basename "$OUT")"
dotnet "$CSC" -nologo -nostdlib+ -target:winexe -langversion:7.3 -codepage:65001 -platform:anycpu \
  -out:"$TMPOUT" \
  -win32manifest:src/app.manifest \
  -win32icon:"$ICON" \
  -resource:src/UI/MainWindow.xaml,MainWindow.xaml -resource:_assets/avatar.png,avatar.png \
  -resource:_assets/reward.png,reward.png -resource:docs/使用说明.txt,Manual.txt -resource:docs/使用说明.en.txt,Manual.en.txt \
  -resource:docs/使用说明.ja.txt,Manual.ja.txt -resource:docs/使用说明.ko.txt,Manual.ko.txt \
  -resource:docs/使用说明.ru.txt,Manual.ru.txt -resource:docs/使用说明.de.txt,Manual.de.txt \
  -resource:"$ICON",app.ico \
  -r:"$FW/mscorlib.dll" -r:"$FW/System.dll" -r:"$FW/System.Core.dll" -r:"$FW/System.Xml.dll" \
  -r:"$FW/System.Drawing.dll" -r:"$FW/System.Xaml.dll" -r:"$FW/System.Web.Extensions.dll" \
  -r:"$FW/System.Windows.Forms.dll" -r:"$FW/WPF/WindowsBase.dll" -r:"$FW/WPF/PresentationCore.dll" \
  -r:"$FW/WPF/PresentationFramework.dll" \
  src/Core/*.cs src/UI/*.cs src/Tools/*.cs src/Program.cs
mkdir -p "$(dirname "$OUT")"
rm -f "$OUT"
mv "$TMPOUT" "$OUT"
echo "BUILD OK -> $OUT"
