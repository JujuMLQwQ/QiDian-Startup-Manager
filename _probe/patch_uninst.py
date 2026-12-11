
import io
P = r"H:\Core\自启动管理器\src\Setup\Installer.cs"
s = io.open(P, encoding="utf-8").read()
s = s.replace("""                else if (s.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase)) dir = s.Substring(6).Trim('"');
            }
""",
"""                else if (s.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase)) dir = s.Substring(6).Trim('"');
            }

            if (!uninstall)
            {
                string selfName = Path.GetFileNameWithoutExtension(Assembly.GetExecutingAssembly().Location);
                if (selfName != null && selfName.StartsWith("卸载", StringComparison.Ordinal)) uninstall = true;
            }
""")
s = s.replace("""                k.SetValue("UninstallString", "\\"" + un + "\\"", RegistryValueKind.String);""",
"""                k.SetValue("UninstallString", "\\"" + un + "\\" --uninstall", RegistryValueKind.String);""")
io.open(P, "w", encoding="utf-8", newline="\n").write(s)
print("detect:", "selfName.StartsWith" in s, "| uninstallString:", '" --uninstall", RegistryValueKind' in s)
