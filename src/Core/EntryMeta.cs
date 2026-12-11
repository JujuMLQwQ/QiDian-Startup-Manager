using System;
using System.Collections.Generic;
using System.IO;

namespace QiDian
{
    /// <summary>一条启动项的自定义属性。键是 StartupEntry.Id；换安装位置或改名会让键失配，这是有意的。</summary>
    public class EntryMetaItem
    {
        public string Id { get; set; }
        public string Note { get; set; }
        public string Tag { get; set; }
        public bool Locked { get; set; }
    }

    /// <summary>
    /// entries.json 的读写。备注、标签、保护锁不属于任何一类启动源（删掉注册表值就跟着没了），
    /// 所以单独存一份，按 Id 对上号。条目数是几十条量级，整份读进内存，写的时候整份落盘。
    /// </summary>
    public static class EntryMeta
    {
        static List<EntryMetaItem> _cache;

        public static List<EntryMetaItem> Load()
        {
            if (_cache != null) return _cache;
            try
            {
                var list = Json.Load<List<EntryMetaItem>>(AppPaths.MetaFile);
                _cache = list == null ? new List<EntryMetaItem>() : list;
            }
            catch (Exception ex) { AppPaths.Log(ex, "读取 entries.json"); _cache = new List<EntryMetaItem>(); }
            return _cache;
        }

        public static EntryMetaItem Get(string id)
        {
            if (!string.IsNullOrEmpty(id))
                foreach (var it in Load())
                    if (it != null && it.Id == id) return it;
            return new EntryMetaItem { Id = id };
        }

        /// <summary>写入；备注、标签都空且没上锁时直接把这条从文件里抹掉，免得越攒越多。</summary>
        public static void Save(string id, string note, string tag, bool locked)
        {
            if (string.IsNullOrEmpty(id)) return;
            var list = Load();
            EntryMetaItem hit = null;
            foreach (var it in list) if (it != null && it.Id == id) { hit = it; break; }
            bool empty = string.IsNullOrEmpty(note) && string.IsNullOrEmpty(tag) && !locked;
            if (empty)
            {
                if (hit != null) list.Remove(hit);
            }
            else
            {
                if (hit == null) { hit = new EntryMetaItem(); hit.Id = id; list.Add(hit); }
                hit.Note = note;
                hit.Tag = tag;
                hit.Locked = locked;
            }
            try { Json.Save(AppPaths.MetaFile, list); }
            catch (Exception ex) { AppPaths.Log(ex, "写入 entries.json"); }
        }

        public static bool IsLocked(string id) { return Get(id).Locked; }
    }
}
