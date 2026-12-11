using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace QiDian
{
    /// <summary>
    /// 提权门面。所有需要管理员权限的写操作都从这里过：
    /// 自己已经是管理员（或正跑在代理进程里）就直接做，否则交给常驻的提权代理（Broker）去做。
    /// 代理没起来时，用一次 UAC 把它拉起来，之后整个会话都不再问。
    /// </summary>
    public static class Priv
    {
        /// <summary>当前进程就是提权代理：一切操作必须本地直做，绝不能再回连自己。</summary>
        public static bool InBroker;

        /// <summary>能不能在本进程里直接完成特权写操作。</summary>
        public static bool CanLocal { get { return InBroker || OsInfo.IsAdmin; } }

        /// <summary>代理是否在线（不主动拉起）。</summary>
        public static bool BrokerUp()
        {
            if (InBroker) return true;
            return Broker.Ping(400);
        }

        /// <summary>
        /// 确保代理可用。start=true 时若不在线就弹一次 UAC 拉起，最多等 9 秒。
        /// 返回 false 表示用户取消了 UAC，或代理起不来。
        /// </summary>
        public static bool Ensure(bool start)
        {
            if (CanLocal) return true;
            if (Broker.Ping(400)) return true;
            if (!start) return false;
            return Broker.StartElevated();
        }

        public static Dictionary<string, object> Exec(string op, Dictionary<string, object> args, out string err)
        {
            return Broker.Call(op, args, 20000, out err);
        }

        public static bool ExecBool(string op, Dictionary<string, object> args, out string err)
        {
            var r = Broker.Call(op, args, 20000, out err);
            if (r == null) return false;
            object ok;
            if (r.TryGetValue("ok", out ok)) return ToBool(ok);
            return false;
        }

        public static bool ToBool(object v)
        {
            if (v == null) return false;
            if (v is bool) return (bool)v;
            string s = v.ToString();
            return s == "true" || s == "True" || s == "1";
        }

        public static string Str(Dictionary<string, object> d, string key, string def)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null) return v.ToString();
            return def;
        }

        public static bool Bool(Dictionary<string, object> d, string key, bool def)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null) return ToBool(v);
            return def;
        }

        public static int Int(Dictionary<string, object> d, string key, int def)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToInt32(v); } catch { }
            }
            return def;
        }
    }
}
