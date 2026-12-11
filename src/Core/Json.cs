using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace QiDian
{
    public static class Json
    {
        private static readonly JavaScriptSerializer Ser = new JavaScriptSerializer();
        static Json() { Ser.MaxJsonLength = 32 * 1024 * 1024; Ser.RecursionLimit = 200; }

        public static string ToText(object o)
        {
            try { return Ser.Serialize(o); } catch (Exception ex) { AppPaths.Log(ex, "Json.ToText"); return "{}"; }
        }

        public static T Load<T>(string path) where T : class
        {
            try
            {
                if (!File.Exists(path)) return null;
                string t = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(t)) return null;
                return Ser.Deserialize<T>(t);
            }
            catch (Exception ex) { AppPaths.Log(ex, "Json.Load " + path); return null; }
        }

        public static void Save(string path, object o)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, ToText(o), new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception ex) { AppPaths.Log(ex, "Json.Save " + path); }
        }


        public static T LoadFromString<T>(string text) where T : class
        {
            try
            {
                if (string.IsNullOrWhiteSpace(text)) return null;
                return Ser.Deserialize<T>(text);
            }
            catch { return null; }
        }

        public static Dictionary<string, object> LoadDict(string path)
        {
            return Load<Dictionary<string, object>>(path);
        }
    }
}
