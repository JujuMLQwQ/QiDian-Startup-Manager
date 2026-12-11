#!/bin/bash
set -u
ROOT="H:/Core/自启动管理器"
T="$LOCALAPPDATA/Temp"
P="$T/qdport_123"
S="$T/qdinst_123"

rm -rf "$P" "$S"; mkdir -p "$P" "$S"
cp "$ROOT/build/启点启动管理器.exe" "$P/启点启动管理器.exe"
cp "$ROOT/dist/启点启动管理器-便携版/使用说明.txt" "$P/" 2>/dev/null
: > "$P/QiDian.portable"
( cd "$P" && ./启点启动管理器.exe --selftest >/dev/null 2>&1; echo "PORTABLE_EXIT=$?" )
grep -h "结果" "$P/QiDianData/selftest.log" 2>/dev/null | tail -1
ls "$P/QiDianData" 2>/dev/null | tr '\n' ' '; echo

cp "$ROOT/build/启点启动管理器-安装版.exe" "$S/setup.exe"
( cd "$S" && ./setup.exe --silent --dir="$S/app" --no-shortcuts >/dev/null 2>&1; echo "INSTALL_EXIT=$?" )
reg query "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\QiDianStartupManager" //v DisplayVersion 2>/dev/null | grep -i displayversion
ls "$S/app" 2>/dev/null | tr '\n' ' '; echo
( cd "$S" && ./setup.exe --silent --uninstall >/dev/null 2>&1; echo "UNINSTALL_EXIT=$?" )
reg query "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\QiDianStartupManager" >/dev/null 2>&1 && echo KEY_STILL_THERE || echo KEY_GONE
test -d "$S/app" && echo DIR_LEFT || echo DIR_GONE

# final UI screenshot with new logo
cp "$ROOT/build/启点启动管理器.exe" "$T/qdshot_123.exe"
( cd "$T" && ./qdshot_123.exe "--shot=H:/Core/自启动管理器/_probe/ui-final.png" >/dev/null 2>&1; echo "SHOT_EXIT=$?" )
ls -l "$ROOT/_probe/ui-final.png"
