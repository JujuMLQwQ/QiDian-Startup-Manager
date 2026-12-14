using System;
using System.Threading;

namespace QiDian
{
    /// <summary>更新检查/自动升级的八个稳定状态；顺序与 Shell.RenderUpdate() 的分支优先序一致。</summary>
    public enum UpdatePhase
    {
        Idle = 0,
        Checking = 1,
        UpToDate = 2,
        Newer = 3,
        Downloading = 4,
        ReadyRestart = 5,
        CheckFailed = 6,
        UpdateFailed = 7
    }

    /// <summary>状态文字的语义色；由 UI 层映射到 Theme.*（Core 层不引用 WPF 画刷）。</summary>
    public enum UpdateTone { Muted, Accent, Success, RiskMed }

    /// <summary>
    /// 一次状态派生的不可变快照。全 readonly 字段，构造后不再变化；
    /// Revision 由 UpdateStateHub.Publish 单调递增地补上，供托盘幂等去重。
    /// </summary>
    public sealed class UpdateSnapshot
    {
        public readonly UpdatePhase Phase;
        public readonly UpdateTone Tone;
        public readonly bool Busy;
        public readonly int Pct;
        public readonly string Latest;
        public readonly string LastCheck;
        public readonly string ShortText;
        public readonly string Title;
        public readonly string Detail;
        public readonly string StatusText;
        public readonly string BadgeText;
        public readonly UpdateTone BadgeTone;
        public readonly string AboutText;
        public readonly bool CanGet;
        public readonly int Revision;

        internal UpdateSnapshot(UpdatePhase phase, UpdateTone tone, bool busy, int pct,
            string latest, string lastCheck, string shortText, string title, string detail,
            string statusText, string badgeText, UpdateTone badgeTone, string aboutText,
            bool canGet, int revision)
        {
            Phase = phase;
            Tone = tone;
            Busy = busy;
            Pct = pct;
            Latest = latest ?? "";
            LastCheck = lastCheck ?? "";
            ShortText = shortText ?? "";
            Title = title ?? "";
            Detail = detail ?? "";
            StatusText = statusText ?? "";
            BadgeText = badgeText ?? "";
            BadgeTone = badgeTone;
            AboutText = aboutText ?? "";
            CanGet = canGet;
            Revision = revision;
        }

        /// <summary>发布时生成带新 Revision 的副本；其余字段逐字不变，保持不可变语义。</summary>
        internal UpdateSnapshot WithRevision(int revision)
        {
            return new UpdateSnapshot(Phase, Tone, Busy, Pct, Latest, LastCheck, ShortText,
                Title, Detail, StatusText, BadgeText, BadgeTone, AboutText, CanGet, revision);
        }
    }

    /// <summary>
    /// 唯一派生点：把 Shell 的可写状态字段折算成一份只读快照。
    /// 纯函数，不碰 UI 控件、不读 Dispatcher、不写 Settings、不发网络。
    /// </summary>
    public static class UpdateState
    {
        /// <summary>八态优先序严格照抄 v1.25.3 RenderUpdate() 的分支顺序，避免改历史行为。</summary>
        public static UpdateSnapshot Derive(bool busy, int phase, int pct, string err,
            UpdateChecker.Result upd, string lastCheck, bool autoUpdate, string appVersion, bool silent)
        {
            err = err ?? "";
            string latest = upd == null ? "" : (upd.Latest ?? "");
            string ver = appVersion ?? "";

            UpdatePhase ph;
            UpdateTone tone;
            string shortText, title, detail, badge;
            bool canGet = false;

            // 胶囊文案与颜色沿用 v1.25.3 自己的分支顺序（不受 _updErr 影响），单独派生进同一份快照。
            UpdateTone badgeTone;
            if (phase == 1 || phase == 2 || busy) badgeTone = UpdateTone.Accent;
            else if (upd == null) badgeTone = UpdateTone.Muted;
            else if (!upd.Ok) badgeTone = UpdateTone.RiskMed;
            else if (upd.Newer) badgeTone = UpdateTone.Accent;
            else badgeTone = UpdateTone.Success;

            if (phase == 1)
            {
                ph = UpdatePhase.Downloading; tone = UpdateTone.Accent;
                shortText = I18n.T("下载中") + " " + pct + "%";
                title = I18n.T("正在下载更新") + " " + pct + "%";
                detail = I18n.T("下载完成后会自动替换并重启，可点「暂不更新」取消");
                badge = I18n.T("正在下载更新") + " " + pct + "%";
                canGet = true;
            }
            else if (phase == 2)
            {
                ph = UpdatePhase.ReadyRestart; tone = UpdateTone.Accent;
                shortText = I18n.T("即将重启");
                title = I18n.T("更新已就绪，即将重启");
                detail = I18n.T("新版本会在重启后生效");
                badge = I18n.T("即将重启");
            }
            else if (err.Length > 0)
            {
                ph = UpdatePhase.UpdateFailed; tone = UpdateTone.RiskMed;
                shortText = I18n.T("更新失败");
                title = I18n.T("自动更新失败");
                detail = I18n.T(err);
                badge = BadgeFor(busy, upd);
                if (upd != null && upd.Ok && upd.Newer) canGet = true;
            }
            else if (busy)
            {
                ph = UpdatePhase.Checking; tone = UpdateTone.Accent;
                shortText = I18n.T("检查中…");
                title = I18n.T("正在检查…");
                detail = I18n.T("正在向 GitHub 查询最新版本");
                badge = I18n.T("正在检查…");
            }
            else if (upd == null)
            {
                ph = UpdatePhase.Idle; tone = UpdateTone.Muted;
                shortText = "";
                title = I18n.T("尚未检查");
                detail = I18n.T("按需检查 GitHub 上的最新版本");
                badge = I18n.T("检查更新");
            }
            else if (!upd.Ok)
            {
                ph = UpdatePhase.CheckFailed; tone = UpdateTone.RiskMed;
                shortText = I18n.T("检查失败");
                title = I18n.T("检查失败");
                detail = I18n.LogText(I18n.T(upd.Error));
                badge = I18n.T("检查失败");
            }
            else if (upd.Newer)
            {
                ph = UpdatePhase.Newer; tone = UpdateTone.Accent;
                shortText = I18n.T("有新版") + " v" + latest;
                title = I18n.T("发现新版本") + " v" + latest;
                detail = I18n.T("当前版本") + " v" + ver + " · " +
                    (autoUpdate ? I18n.T("可以自动升级到新版本") : I18n.T("点「去下载」打开发布页"));
                badge = I18n.T("发现新版本") + " v" + latest;
                canGet = true;
            }
            else
            {
                ph = UpdatePhase.UpToDate; tone = UpdateTone.Success;
                shortText = I18n.T("已是最新") + " v" + ver;
                title = I18n.T("已是最新版本") + " v" + ver;
                detail = I18n.T("GitHub 上没有更新的正式版");
                badge = I18n.T("已是最新");
            }

            // 状态栏：静默路径只加一次轻量回执前缀；失败结论带完整原因；发现新版沿用旧版「去关于页」提示。
            string body = title;
            if (ph == UpdatePhase.CheckFailed || ph == UpdatePhase.UpdateFailed)
            {
                if (detail.Length > 0) body += " · " + detail;
            }
            else if (ph == UpdatePhase.Newer)
                body += " · " + I18n.T("去「关于」页下载");
            string status = silent ? I18n.T("已自动检查更新") + " · " + body : body;
            string about = busy ? I18n.T("正在检查…") : (upd == null ? I18n.T("尚未检查") : title);

            return new UpdateSnapshot(ph, tone, ph == UpdatePhase.Checking, pct, latest,
                lastCheck, shortText, title, detail, status, badge, badgeTone, about, canGet, 0);
        }

        /// <summary>设计 §1.3 的 8 参签名重载，便于白盒断言按原始契约调用。</summary>
        public static UpdateSnapshot Derive(bool busy, int phase, int pct, string err,
            UpdateChecker.Result upd, string lastCheck, bool autoUpdate, string appVersion)
        {
            return Derive(busy, phase, pct, err, upd, lastCheck, autoUpdate, appVersion, false);
        }

        /// <summary>标题栏胶囊的文案口径：与 v1.25.3 的分支顺序逐字一致（不受 _updErr 影响）。</summary>
        static string BadgeFor(bool busy, UpdateChecker.Result upd)
        {
            if (busy) return I18n.T("正在检查…");
            if (upd == null) return I18n.T("检查更新");
            if (!upd.Ok) return I18n.T("检查失败");
            if (upd.Newer) return I18n.T("发现新版本") + " v" + upd.Latest;
            return I18n.T("已是最新");
        }
    }

    /// <summary>
    /// 只读静态桥：不保存业务状态、不起定时器、不触网。
    /// Current 是 Shell.RenderUpdate() 最近一次 Publish 的不可变副本；
    /// 构造后即有一个 Idle 初始快照，永不为 null。
    /// </summary>
    public static class UpdateStateHub
    {
        static int _revision;
        static int _checkCount;
        static UpdateSnapshot _current = UpdateState.Derive(false, 0, 0, "", null, "", true, App.Version, false);

        public static UpdateSnapshot Current { get { return _current; } }
        public static int CheckCount { get { return Thread.VolatileRead(ref _checkCount); } }

        /// <summary>同步派发；契约：Publish 必须在 UI 线程调用。</summary>
        public static event Action Changed;

        /// <summary>唯一发布点；Interlocked 自增 Revision 后覆盖只读副本。</summary>
        public static void Publish(UpdateSnapshot s)
        {
            if (s == null) return;
            int rev = Interlocked.Increment(ref _revision);
            _current = s.WithRevision(rev);
            var h = Changed;
            if (h == null) return;
            try { h(); }
            catch (Exception ex) { AppPaths.Log(ex, "更新状态派发"); }
        }

        /// <summary>只计数，不参与状态判定；供探针断言单次启动最多一次检查请求。</summary>
        public static void NoteCheck(bool silent) { Interlocked.Increment(ref _checkCount); }

        /// <summary>仅 PageProbe 用：注入一份快照做真实菜单断言，不触网、不写盘。</summary>
        public static void InjectForProbe(UpdateSnapshot s) { Publish(s); }
    }
}
