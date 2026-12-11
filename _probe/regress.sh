set +e
T="$LOCALAPPDATA/Temp/qdshot"; D="$LOCALAPPDATA/Programs/QiDianRegress"
cd "$T" || exit 1
rm -rf "$D"
./setup.exe --silent --dir="$D" >/dev/null; echo "INSTALL_EXIT=$?"
"$D/卸载.exe" --silent; echo "UNINSTALL_EXIT=$?"
sleep 6
echo "--- after 6s ---"
ls -la "$D" 2>&1 | tail -3
test -d "$D" && echo "DIR_REMAINS" || echo "DIR_GONE"
