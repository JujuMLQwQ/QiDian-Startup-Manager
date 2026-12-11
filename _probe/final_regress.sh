set +e
T="$LOCALAPPDATA/Temp/qdshot"; D="$LOCALAPPDATA/Programs/QiDianFinal"
cd "$T" || exit 1
rm -rf "$D"
./setup.exe --silent --dir="$D"; echo "INSTALL_EXIT=$?"
ls -1 "$D" | tr '\n' ' '; echo
reg query "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\QiDianStartupManager" 2>&1 | grep -c REG_SZ
"$D/卸载.exe" --silent; echo "UNINSTALL_EXIT=$?"
sleep 6
test -d "$D" && echo "DIR_REMAINS" || echo "DIR_GONE"
reg query "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\QiDianStartupManager" >/dev/null 2>&1 && echo "KEY_REMAINS" || echo "KEY_GONE"
ls "$USERPROFILE/Desktop" | grep 启点 || echo "DESKTOP_CLEAN"
