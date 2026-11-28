// 화면 — Flying Papers 스타일 참고: 보라 바탕, 노란 굵은 제목, 그림자 없는 6px 카드, 알약 버튼, 고정폭 작은 라벨.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DuLauncher
{
    static class Theme
    {
        public static readonly Color Violet = Hex(0x8584bd), Lilac = Hex(0x61609a), HiVis = Hex(0xf4ed36), Buttery = Hex(0xf9cc73),
            Pink = Hex(0xf8c1ba), Red = Hex(0xc94245), Ink = Hex(0x1a1a1a), Bone = Hex(0xf9f5f2);
        static Color Hex(int v) { return Color.FromArgb(v >> 16, (v >> 8) & 255, v & 255); }

        public static float S = 1f;   // 화면 배율 (96dpi = 1)
        public static int P(float px) { return (int)Math.Round(px * S); }

        static readonly HashSet<string> have = new HashSet<string>(new InstalledFontCollection().Families.Select(f => f.Name));
        static string First(params string[] names) { return names.FirstOrDefault(have.Contains) ?? SystemFonts.MessageBoxFont.Name; }
        // 글꼴: Pretendard → Noto Sans KR → 맑은 고딕 (font-pretendard-noto 규칙), 숫자·라벨은 고정폭
        public static readonly string Sans = First("Pretendard", "Noto Sans KR", "맑은 고딕");
        public static readonly string Display = have.Contains("Pretendard Black") ? "Pretendard Black" : have.Contains("Noto Sans KR Black") ? "Noto Sans KR Black" : Sans;
        public static readonly string Mono = First("Cascadia Mono", "Consolas");

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    enum PillStyle { Filled, Outline, Link }

    // 알약 버튼: Filled = 크림 채움, Outline = 2px 테두리, Link = 밑줄 글자
    class Pill : Control
    {
        public PillStyle Style;
        public Color Ink = Theme.Ink, Under = Theme.Bone;
        bool hover;

        public Pill(string text, PillStyle style)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Style = style;
            Cursor = Cursors.Hand;
            SetText(text);
        }

        public void SetText(string text)
        {
            Text = text;
            Font = Style == PillStyle.Link ? new Font(Theme.Mono, 9f, FontStyle.Underline) : new Font(Theme.Sans, 10f, FontStyle.Bold);
            var sz = TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPadding);
            Size = Style == PillStyle.Link ? new Size(sz.Width + Theme.P(4), Theme.P(32)) : new Size(sz.Width + Theme.P(34), Theme.P(34));
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Under);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color ink = Enabled ? Ink : Color.FromArgb(110, Ink), bg = Under;
            float w = Theme.P(2);
            var r = new RectangleF(w / 2, w / 2, Width - w - 1, Height - w - 1);
            if (Style == PillStyle.Filled)
            {
                bg = hover && Enabled ? Theme.HiVis : Theme.Bone;
                using (var path = Theme.Round(r, r.Height / 2)) using (var b = new SolidBrush(bg)) g.FillPath(b, path);
                ink = Enabled ? Color.Black : Color.FromArgb(120, Color.Black);
            }
            else if (Style == PillStyle.Outline)
            {
                if (hover && Enabled) { bg = Ink; ink = Under; using (var path = Theme.Round(r, r.Height / 2)) using (var b = new SolidBrush(Ink)) g.FillPath(b, path); }
                using (var path = Theme.Round(r, r.Height / 2)) using (var pen = new Pen(Enabled ? Ink : Color.FromArgb(110, Ink), w)) g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ink, bg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // 앱 카드 하나. 상태에 따라 바탕색: 설치됨 = 크림, 업데이트 있음 = 분홍, 설치 안 됨 = 짙은 라일락
    class Card : Control
    {
        public readonly AppInfo App;
        public readonly Pill Main = new Pill("실행", PillStyle.Outline), Second = new Pill("다시 설치", PillStyle.Link), Page = new Pill("릴리스", PillStyle.Link);
        Color fill = Theme.Bone, ink = Theme.Ink;
        string versions = "", stamp = "확인 중", note = "";

        public Card(AppInfo app)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            App = app;
            Size = new Size(Theme.P(388), Theme.P(150));
            Margin = new Padding(0, 0, Theme.P(20), Theme.P(20));
            Controls.AddRange(new Control[] { Main, Second, Page });
        }

        // installed: null = 안 깔림, rel: null = 확인 전/실패
        public void Apply(string installed, Release rel, string err, bool needs, bool busy)
        {
            bool has = installed != null;
            fill = !has ? Theme.Lilac : needs ? Theme.Pink : Theme.Bone;
            ink = !has ? Theme.Bone : Theme.Ink;
            versions = (has ? "설치 " + (installed == "?" ? "됨" : installed) : "설치 안 됨") + (rel != null ? "   최신 " + rel.Ver : "");
            stamp = err != null ? "확인 실패" : rel == null ? "확인 중" : !has ? "NEW" : needs ? "UPDATE" : "최신";
            note = err ?? "";

            if (!has) { Main.Style = PillStyle.Filled; Main.SetText("설치"); Main.Enabled = !busy && rel != null; Second.Visible = false; }
            else if (needs) { Main.Style = PillStyle.Filled; Main.SetText("업데이트"); Main.Enabled = !busy; Second.SetText("실행"); Second.Visible = true; Second.Enabled = true; }
            else { Main.Style = PillStyle.Outline; Main.SetText("실행"); Main.Enabled = true; Second.SetText("다시 설치"); Second.Visible = rel != null; Second.Enabled = !busy; }
            foreach (var p in new[] { Main, Second, Page }) { p.Under = fill; p.Ink = ink; p.Invalidate(); }

            int pad = Theme.P(17), y = Height - pad - Main.Height;
            Main.Location = new Point(pad, y);
            Second.Location = new Point(Main.Right + Theme.P(14), y + (Main.Height - Second.Height) / 2);
            Page.Location = new Point(Width - pad - Page.Width, y + (Main.Height - Page.Height) / 2);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Violet);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Round(new RectangleF(0, 0, Width - 1, Height - 1), Theme.P(6))) using (var b = new SolidBrush(fill)) g.FillPath(b, path);
            int pad = Theme.P(17);
            using (var f = new Font(Theme.Sans, 14f, FontStyle.Bold))
                TextRenderer.DrawText(g, App.Name, f, new Point(pad, pad - Theme.P(2)), ink, fill, TextFormatFlags.NoPadding);
            using (var f = new Font(Theme.Mono, 9f))
            {
                TextRenderer.DrawText(g, versions, f, new Point(pad, pad + Theme.P(34)), ink, fill, TextFormatFlags.NoPadding);
                if (note != "")
                    TextRenderer.DrawText(g, note, f, new Rectangle(pad, pad + Theme.P(54), Width - 2 * pad, Theme.P(18)), Theme.Red, fill, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                // 도장 라벨: 테두리 1px, 둥글리지 않음
                var sz = TextRenderer.MeasureText(stamp, f, Size.Empty, TextFormatFlags.NoPadding);
                var r = new Rectangle(Width - pad - sz.Width - Theme.P(12), pad, sz.Width + Theme.P(12), sz.Height + Theme.P(8));
                Color c = stamp == "확인 실패" ? Theme.Red : ink;
                using (var pen = new Pen(c, Math.Max(1, Theme.P(1)))) g.DrawRectangle(pen, r);
                TextRenderer.DrawText(g, stamp, f, r, c, fill, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }

    class MainForm : Form
    {
        public bool RestartAfterUpdate;
        readonly FlowLayoutPanel grid = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Violet };
        readonly Panel header = new Panel { Dock = DockStyle.Top, BackColor = Theme.Violet };
        readonly Pill allBtn = new Pill("모두 설치·업데이트", PillStyle.Outline) { Ink = Theme.HiVis, Under = Theme.Violet };
        readonly Pill refreshBtn = new Pill("새로 확인", PillStyle.Link) { Ink = Theme.Bone, Under = Theme.Violet };
        readonly Label status = new Label { Dock = DockStyle.Bottom, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, BackColor = Theme.Lilac, ForeColor = Theme.Bone };
        readonly Dictionary<AppInfo, Release> latest = new Dictionary<AppInfo, Release>();
        readonly Dictionary<AppInfo, string> errors = new Dictionary<AppInfo, string>();
        readonly List<Card> cards = new List<Card>();
        bool busy;

        public MainForm()
        {
            using (var g = CreateGraphics()) Theme.S = g.DpiX / 96f;
            Text = App.Name + " v" + App.Version;
            Font = new Font(Theme.Sans, 10f);
            BackColor = Theme.Violet;
            AutoScaleMode = AutoScaleMode.None;
            int pad = Theme.P(24);
            ClientSize = new Size(Theme.P(388 * 2 + 20) + 2 * pad + SystemInformation.VerticalScrollBarWidth, Theme.P(760));
            MinimumSize = new Size(Theme.P(460), Theme.P(400));
            StartPosition = FormStartPosition.CenterScreen;

            header.Height = Theme.P(118);
            header.Paint += PaintHeader;
            header.Controls.AddRange(new Control[] { allBtn, refreshBtn });
            header.Resize += (s, e) => PlaceHeader();
            grid.Padding = new Padding(pad, Theme.P(4), 0, pad);
            status.Height = Theme.P(34);
            status.Padding = new Padding(pad, 0, 0, 0);
            status.Font = new Font(Theme.Mono, 9f);
            foreach (var a in Catalog.All)
            {
                var c = new Card(a);
                var app = a;
                c.Main.Click += (s, e) => { if (app.InstalledVersion() != null && !Needs(app)) Run(app); else InstallMany(new List<AppInfo> { app }); };
                c.Second.Click += (s, e) => { if (Needs(app)) Run(app); else InstallMany(new List<AppInfo> { app }); };
                c.Page.Click += (s, e) => Process.Start(latest.ContainsKey(app) ? latest[app].Page : "https://github.com/" + app.Repo + "/releases");
                c.DoubleClick += (s, e) => Run(app);
                cards.Add(c);
                grid.Controls.Add(c);
            }
            Controls.Add(grid);
            Controls.Add(header);
            Controls.Add(status);
            PlaceHeader();

            allBtn.Click += (s, e) => InstallAll();
            refreshBtn.Click += (s, e) => CheckAll();
            Shown += (s, e) => { CheckAll(); CheckSelfUpdate(); };
            FormClosing += (s, e) =>
            {
                if (busy && MessageBox.Show(this, "설치 중입니다. 그래도 닫을까요?", App.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    e.Cancel = true;
            };
        }

        void PlaceHeader()
        {
            int pad = Theme.P(24), y = Theme.P(30);
            allBtn.Location = new Point(header.Width - pad - allBtn.Width - SystemInformation.VerticalScrollBarWidth, y);
            refreshBtn.Location = new Point(allBtn.Left - Theme.P(18) - refreshBtn.Width, y + (allBtn.Height - refreshBtn.Height) / 2);
            header.Invalidate();
        }

        void PaintHeader(object sender, PaintEventArgs e)
        {
            int pad = Theme.P(24);
            using (var f = new Font(Theme.Display, 30f, FontStyle.Bold))
                TextRenderer.DrawText(e.Graphics, "Du 런처", f, new Point(pad - Theme.P(3), Theme.P(14)), Theme.HiVis, Theme.Violet, TextFormatFlags.NoPadding);
            using (var f = new Font(Theme.Mono, 9f))
                TextRenderer.DrawText(e.Graphics, "프로그램 " + Catalog.All.Length + "개 · v" + App.Version + " · 개발자 " + App.Author, f,
                    new Point(pad, Theme.P(78)), Theme.Bone, Theme.Violet, TextFormatFlags.NoPadding);
        }

        void Post(Action a) { if (!IsDisposed) BeginInvoke(a); }

        // 업데이트가 필요하면 true (안 깔렸거나 최신보다 낮음)
        bool Needs(AppInfo a)
        {
            if (!latest.ContainsKey(a)) return false;
            string v = a.InstalledVersion();
            return v == null || (v != "?" && Updater.IsNewer(latest[a].Ver, v));
        }

        void RefreshAll()
        {
            foreach (var c in cards)
                c.Apply(c.App.InstalledVersion(), latest.ContainsKey(c.App) ? latest[c.App] : null, errors.ContainsKey(c.App) ? errors[c.App] : null, Needs(c.App), busy);
            allBtn.Enabled = refreshBtn.Enabled = !busy;
        }

        void CheckAll()
        {
            latest.Clear(); errors.Clear();
            RefreshAll();
            status.Text = "GitHub 에서 최신 버전 확인 중…";
            // shortcut: 켤 때마다 GitHub API 를 앱 수만큼 부른다(토큰 없이 시간당 60번). 한도에 걸리면 캐시를 둘 것.
            var tasks = Catalog.All.Select(a => Task.Run(() =>
            {
                Release r = null; string err = null;
                try { r = Catalog.Latest(a); }
                catch (System.Net.WebException e) { err = e.Response is System.Net.HttpWebResponse && (int)((System.Net.HttpWebResponse)e.Response).StatusCode == 403 ? "GitHub 확인 한도 초과(1시간 뒤 다시)" : e.Message; }
                catch (Exception e) { err = e.Message; }
                Post(() =>
                {
                    if (r != null) latest[a] = r; else errors[a] = err;
                    RefreshAll();
                });
            })).ToArray();
            Task.Factory.ContinueWhenAll(tasks, _ => Post(() =>
            {
                int n = Catalog.All.Count(Needs);
                status.Text = errors.Count > 0 ? "일부 프로그램을 확인하지 못했습니다." : n == 0 ? "모두 최신입니다." : "설치·업데이트할 프로그램 " + n + "개";
            }));
        }

        void Run(AppInfo a)
        {
            if (a.InstalledVersion() == null) return;
            try { Catalog.Launch(a); }
            catch (Exception e) { MessageBox.Show(this, e.Message, "실행 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void InstallAll()
        {
            var todo = Catalog.All.Where(Needs).ToList();
            if (todo.Count == 0) { MessageBox.Show(this, "설치·업데이트할 프로그램이 없습니다.", App.Name); return; }
            if (MessageBox.Show(this, "다음 프로그램을 설치·업데이트합니다.\n\n" + string.Join("\n", todo.Select(a => "· " + a.Name + " → " + latest[a].Ver)),
                App.Name, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
                InstallMany(todo);
        }

        void InstallMany(List<AppInfo> apps)
        {
            if (busy || apps.Any(a => !latest.ContainsKey(a))) return;
            busy = true; RefreshAll();
            var failed = new List<string>();
            Task.Run(() =>
            {
                foreach (var a in apps)
                {
                    var app = a;
                    Post(() => status.Text = app.Name + " 설치 중…");
                    try { Catalog.Install(app, latest[app]); }
                    catch (Exception e) { failed.Add(app.Name + ": " + e.Message); }
                    Post(RefreshAll);
                }
                Post(() =>
                {
                    busy = false; RefreshAll();
                    status.Text = failed.Count == 0 ? "설치 끝." : "설치 실패 " + failed.Count + "개";
                    if (failed.Count > 0) MessageBox.Show(this, string.Join("\n\n", failed), "설치 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                });
            });
        }

        // 런처 자체 업데이트: 시작할 때 한 번 확인
        void CheckSelfUpdate()
        {
            Task.Run(() =>
            {
                try
                {
                    var found = Updater.Check();
                    if (found != null) Post(() => OnSelfUpdate(found));
                }
                catch { }   // 인터넷이 없거나 릴리스가 없으면 조용히 넘어간다
            });
        }

        void OnSelfUpdate(Updater.Found found)
        {
            if (busy) return;
            string notes = found.Notes.Length > 600 ? found.Notes.Substring(0, 600) : found.Notes;
            if (MessageBox.Show(this, App.Name + " 새 버전 v" + found.Ver + " 이 있습니다. 지금 업데이트할까요?\n\n" + notes, App.Name,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try { Updater.Install(found); }
            catch (Exception e)
            {
                MessageBox.Show(this, e.Message, "업데이트 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            RestartAfterUpdate = true;
            Close();
        }
    }
}
