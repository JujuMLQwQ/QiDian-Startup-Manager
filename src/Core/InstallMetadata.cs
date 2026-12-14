using System;
using System.IO;
using Microsoft.Win32;

namespace QiDian
{
    /// <summary>v1.25.5 R10：安装版自动升级只 copy /Y 换 exe，卸载键 DisplayVersion 停在旧版，
    /// 导致 Setup.Compare 防降级/同版本重装判定失真。由新 exe 启动时幂等校准，只写两个值。</summary>
    /// <remarks>设计边界：只读/写 HKCU 的既有卸载键；不创建键、不删除键或值、不写 HKLM、
    /// 不改 Run 值、快捷方式与其它卸载键值；与 apply.bat 完全解耦，异常一律只落日志不影响启动。</remarks>
    public static class InstallMetadata
    {
        /// <summary>与 QiDianSetup.Program.UninstallKey 一致。</summary>
        public const string DefaultUninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\QiDianStartupManager";

        /// <summary>探针注入专用：隔离回归指向 Probe 键，避免碰真机键；正式运行恒为默认键。</summary>
        public static string UninstallKey
        {
            get
            {
                try
                {
                    string injected = Environment.GetEnvironmentVariable("QIDIAN_UNINSTALL_KEY");
                    return string.IsNullOrEmpty(injected) ? DefaultUninstallKey : injected;
                }
                catch
                {
                    return DefaultUninstallKey;
                }
            }
        }

        /// <summary>纯判定：给定键版本与目录，是否应校准到 App.Version。供 SelfTest 与探针断言，不碰注册表。</summary>
        /// <param name="displayVersion">卸载键里的 DisplayVersion，可为空。</param>
        /// <param name="installLocation">卸载键里的 InstallLocation，可为空。</param>
        /// <param name="portable">当前进程是否为便携版（exe 同目录有 QiDian.portable）。</param>
        /// <returns>仅在「安装版 + 键版本低于当前版本 + 安装目录与 exe 目录一致」时为真。</returns>
        public static bool NeedsSync(string displayVersion, string installLocation, bool portable)
        {
            if (portable) return false;
            if (string.IsNullOrEmpty(displayVersion)) return false;
            if (string.IsNullOrEmpty(installLocation)) return false;
            if (string.IsNullOrEmpty(AppPaths.ExeDir)) return false;

            // 目录归一后大小写不敏感比较：InstallLocation 是安装器写下的绝对路径，
            // 与当前 exe 目录不一致说明这份 exe 不是那次安装的产物，绝不动别人的卸载键。
            string a;
            string b;
            try
            {
                a = Path.GetFullPath(installLocation).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                b = Path.GetFullPath(AppPaths.ExeDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch
            {
                return false;
            }
            if (!string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return false;

            // 只允许向前校准：同版本与更高版本一律不写；不可解析段按 0 处理，会被当作旧版本自愈校准；绝不把更高版本写低。
            return UpdateChecker.Compare(displayVersion, App.Version) < 0;
        }

        /// <summary>幂等校准：仅 NeedsSync 为真时写 DisplayVersion / EstimatedSize。
        /// 不创建键、不删除键或值、不写 HKLM、不改 Run 值/快捷方式/其它卸载键值。</summary>
        /// <returns>"synced:旧->新" / "skip:portable" / "skip:no-key" / "skip:no-need" /
        /// "skip:readonly" / "failed:&lt;信息&gt;"。</returns>
        public static string Sync()
        {
            try
            {
                if (AppPaths.Portable) return "skip:portable";

                string key = UninstallKey;
                string oldVersion;
                string location;
                using (RegistryKey read = Registry.CurrentUser.OpenSubKey(key, false))
                {
                    if (read == null) return "skip:no-key";
                    oldVersion = read.GetValue("DisplayVersion", null) as string;
                    location = read.GetValue("InstallLocation", null) as string;
                }
                if (!NeedsSync(oldVersion, location, false)) return "skip:no-need";

                // v1.25.5 P3 收紧：长度先算好再开可写句柄，异常时返回 failed 且不会只写入前一半。
                int sizeKiB = (int)(new FileInfo(AppPaths.ExePath).Length / 1024);
                using (RegistryKey write = Registry.CurrentUser.OpenSubKey(key, true))
                {
                    if (write == null) return "skip:readonly";
                    write.SetValue("DisplayVersion", App.Version, RegistryValueKind.String);
                    write.SetValue("EstimatedSize", sizeKiB, RegistryValueKind.DWord);
                }
                AppPaths.Log("卸载键版本校准 " + oldVersion + " -> " + App.Version + " 键=" + key);
                return "synced:" + oldVersion + "->" + App.Version;
            }
            catch (Exception ex)
            {
                try { AppPaths.Log(ex, "卸载键校准"); } catch { }
                return "failed:" + ex.GetType().Name + ": " + ex.Message;
            }
        }
    }
}
