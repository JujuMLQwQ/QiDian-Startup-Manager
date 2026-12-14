using System;
using System.IO;
using System.Reflection;

namespace QiDian
{
    /// <summary>
    /// 给启点自身在桌面创建快捷方式。便携版没有安装器，这里补上同一个入口；
    /// 安装时勾掉「创建桌面快捷方式」的用户也能事后补建。
    /// 工程边界：只在桌面新增一个 .lnk，绝不覆盖、绝不删除桌面上的任何已有文件，
    /// 不写注册表、不改启动项、不需要提权（桌面属于当前用户）。
    /// </summary>
    static class DesktopShortcut
    {
        /// <summary>必须与安装器 Program.AppName 一致，这样补建出来的图标和安装版同名、可互相识别。</summary>
        public const string LnkName = "启点启动管理器";

        /// <summary>仅页面探针使用：把桌面重定向到隔离目录，避免专项测试污染真实桌面。正常运行始终为 null。</summary>
        internal static string TestDir { get; set; }

        public static string DesktopDir
        {
            get
            {
                return string.IsNullOrEmpty(TestDir)
                    ? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
                    : TestDir;
            }
        }

        public static string LnkPath { get { return Path.Combine(DesktopDir, LnkName + ".lnk"); } }

        /// <summary>读 .lnk 的 TargetPath；不是快捷方式或读失败时返回 null。</summary>
        public static string ReadTarget(string lnk)
        {
            try
            {
                if (!File.Exists(lnk)) return null;
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return null;
                object sh = Activator.CreateInstance(t);
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                object v = t.InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null);
                return v == null ? null : v.ToString();
            }
            catch { return null; }
        }

        /// <summary>
        /// 结果：created（新建成功）/ exists-ours（同名且已指向当前启点）/ name-conflict（同名但是别的文件）/ failed。
        /// detail 返回相关路径或异常信息，供界面给出可核对的提示。
        /// </summary>
        public static string Create(out string detail)
        {
            detail = "";
            try
            {
                string dir = DesktopDir;
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { detail = dir; return "failed"; }

                string lnk = Path.Combine(dir, LnkName + ".lnk");
                if (File.Exists(lnk))
                {
                    detail = lnk;
                    string target = ReadTarget(lnk);
                    return string.Equals(target, AppPaths.ExePath, StringComparison.OrdinalIgnoreCase)
                        ? "exists-ours" : "name-conflict";
                }

                Write(lnk);
                if (!File.Exists(lnk)) { detail = lnk; return "failed"; }
                detail = lnk;
                AppPaths.Log("已创建桌面快捷方式：" + lnk + " -> " + AppPaths.ExePath);
                return "created";
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "创建桌面快捷方式");
                detail = ex.Message;
                return "failed";
            }
        }

        /// <summary>属性与安装器 Setup.Shortcut 保持一致：目标、工作目录、图标、描述。</summary>
        static void Write(string lnk)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            if (t == null) throw new Exception("WScript.Shell 不可用");
            object sh = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { AppPaths.ExePath });
            t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { AppPaths.ExeDir });
            t.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { AppPaths.ExePath + ",0" });
            t.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { LnkName });
            t.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }
    }
}
