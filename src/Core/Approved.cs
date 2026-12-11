using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace QiDian
{
    /// <summary>
    /// 任务管理器那套「软禁用」：往 Explorer\StartupApproved 下写一个二进制标记，
    /// 首字节 2 = 启用、3 = 禁用。启动项本身留在原地，随时能再打开，也不会丢用户的命令。
    /// </summary>
    public static class Approved
    {
        public const string Root = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";
        public const string FolderKey = Root + @"\StartupFolder";

        static RegistryHive HiveOf(string hive)
        {
            return (hive == "HKLM" || hive == "HKLM32") ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
        }

        /// <summary>注册表项对应的标记子键：32 位程序走 Run32，其余走 Run。</summary>
        public static string RunKeyOf(string hive)
        {
            return Root + (hive == "HKLM32" ? @"\Run32" : @"\Run");
        }

        /// <summary>启动文件夹项对应的标记 hive（公共文件夹是机器级）。</summary>
        public static string FolderHive(bool machine)
        {
            return machine ? "HKLM" : "HKCU";
        }

        public static bool IsDisabled(string hive, string subKey, string valueName)
        {
            if (!OsInfo.HasStartupApproved || string.IsNullOrEmpty(valueName)) return false;
            try
            {
                using (var root = RegistryKey.OpenBaseKey(HiveOf(hive), RegistryView.Registry64))
                using (var k = root.OpenSubKey(subKey, false))
                {
                    if (k == null) return false;
                    byte[] b = k.GetValue(valueName) as byte[];
                    if (b == null || b.Length == 0) return false;
                    return b[0] != 2;
                }
            }
            catch { return false; }
        }

        /// <summary>写标记；用户级直接写，机器级交给提权代理。</summary>
        public static bool Set(string hive, string subKey, string valueName, bool disabled)
        {
            if (!OsInfo.HasStartupApproved || string.IsNullOrEmpty(valueName)) return false;
            byte[] b = new byte[12];
            b[0] = (byte)(disabled ? 3 : 2);
            if (hive == "HKCU") return WriteLocal(hive, subKey, valueName, b);

            var a = new Dictionary<string, object>();
            a["hive"] = hive;
            a["key"] = subKey;
            a["name"] = valueName;
            a["data"] = Convert.ToBase64String(b);
            string err;
            bool ok = Priv.ExecBool("reg.bytes", a, out err);
            if (err != null) AppPaths.Log("写启动项标记失败：" + err);
            return ok;
        }

        internal static bool WriteLocal(string hive, string subKey, string valueName, byte[] data)
        {
            try
            {
                using (var root = RegistryKey.OpenBaseKey(HiveOf(hive), RegistryView.Registry64))
                using (var k = root.CreateSubKey(subKey))
                {
                    if (k == null) return false;
                    k.SetValue(valueName, data, RegistryValueKind.Binary);
                    return true;
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "Approved.Write"); return false; }
        }
    }
}
