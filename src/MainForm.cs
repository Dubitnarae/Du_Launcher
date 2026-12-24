// 화면 — 참고 스타일(refero "ElevenLabs" 기록): 미색 종이 바탕, 검정 글자, 1px 가는 테두리, 얇은 큰 제목,
// 검정 채움 / 미색 테두리 알약 버튼 한 쌍, 20px 둥근 카드, 그림자 없음. 색은 상태 점에만 조금 쓴다.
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
        public static readonly Color Eggshell = Hex(0xfdfcfc), Taupe = Hex(0xf5f3f1), Stone = Hex(0xebe8e4), Edge = Hex(0xe5e5e5),
            Ink = Hex(0x000000), Graphite = Hex(0x44403b), Smoke = Hex(0x777169), Ash = Hex(0xa59f97), Ember = Hex(0xff4704);
        static Color Hex(int v) { return Color.FromArgb(v >> 16, (v >> 8) & 255, v & 255); }

        public static float S = 1f;   // 화면 배율 (96dpi = 1)
        public static int P(float px) { return (int)Math.Round(px * S); }

        static readonly HashSet<string> have = new HashSet<string>(new InstalledFontCollection().Families.Select(f => f.Name));
        static string First(params string[] names) { return names.FirstOrDefault(have.Contains) ?? SystemFonts.MessageBoxFont.Name; }
        // 글꼴: Pretendard → Noto Sans KR → 맑은 고딕 (font-pretendard-noto 규칙). 제목은 얇은 굵기
        public static readonly string Sans = First("Pretendard", "Noto Sans KR", "맑은 고딕");
        public static readonly string Light = First("Pretendard Light", "Noto Sans KR Light", "Noto Sans KR DemiLight", "맑은 고딕 Semilight", "맑은 고딕");
        public static readonly string Medium = First("Pretendard Medium", "Noto Sans KR Medium", "맑은 고딕");

        // 제목 글꼴: exe 안에 넣은 Pretendard SemiBold 일부("Du 런처" 글자만, OFL 이라 이름은 DuLauncherTitle, assets/OFL.txt) — 글꼴 없는 PC 에서도 같게 보인다
        static readonly PrivateFontCollection embedded = new PrivateFontCollection();
        public static readonly FontFamily Title = LoadTitle();
        static FontFamily LoadTitle()
        {
            try
            {
                using (var s = typeof(Theme).Assembly.GetManifestResourceStream("title.ttf"))
                {
                    var b = new byte[s.Length];
                    s.Read(b, 0, b.Length);
                    IntPtr p = System.Runtime.InteropServices.Marshal.AllocCoTaskMem(b.Length);   // 프로그램 끝까지 둔다 (GDI+ 가 계속 읽음)
                    System.Runtime.InteropServices.Marshal.Copy(b, 0, p, b.Length);
                    embedded.AddMemoryFont(p, b.Length);
                    return embedded.Families[0];
                }
            }
            catch (Exception) { return new FontFamily(Medium); }
        }

        // 앱 아이콘(assets\apps\<저장소>.png) — 안 깔린 앱도 보이게 exe 에 넣는다. 아이콘이 없는 앱은 null
        public static Image AppIcon(AppInfo a)
        {
            var s = typeof(Theme).Assembly.GetManifestResourceStream(a.Repo.Split('/')[1] + ".png");
            return s == null ? null : Image.FromStream(s);   // Image 가 스트림을 계속 읽으므로 닫지 않는다
        }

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

    enum PillStyle { Filled, Outline, Ghost }

    // 알약 버튼: Filled = 검정 채움, Outline = 미색 채움 + 1px 테두리, Ghost = 글자만(마우스 올리면 옅은 바탕)
    class Pill : Control
    {
        public PillStyle Style;
        public Color Under = Theme.Eggshell;   // 버튼 뒤 바탕색 (모서리 밖)
        bool hover;

        public Pill(string text, PillStyle style)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Style = style;
            Font = new Font(Theme.Medium, 9.5f);
            Cursor = Cursors.Hand;
            SetText(text);
        }

        public void SetText(string text)
        {
            Text = text;
            var sz = TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPadding);
            Size = new Size(sz.Width + Theme.P(Style == PillStyle.Ghost ? 24 : 34), Theme.P(36));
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
            bool on = hover && Enabled;
            Color bg, ink, edge;
            if (Style == PillStyle.Filled) { bg = on ? Theme.Graphite : Theme.Ink; ink = Theme.Eggshell; edge = bg; }
            else if (Style == PillStyle.Outline) { bg = on ? Theme.Taupe : Theme.Eggshell; ink = Theme.Ink; edge = Theme.Edge; }
            else { bg = on ? Theme.Stone : Under; ink = Theme.Graphite; edge = bg; }
            if (!Enabled)
            {
                if (Style == PillStyle.Filled) { bg = edge = Theme.Ash; }
                else ink = Theme.Ash;
            }
            var r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
            using (var path = Theme.Round(r, r.Height / 2))
            {
                using (var b = new SolidBrush(bg)) g.FillPath(b, path);
                using (var pen = new Pen(edge, 1f)) g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ink, bg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // 앱 카드 하나 (20px 둥근 모서리, 그림자 없음). 설치됨 = 옅은 갈색 판, 안 깔림 = 미색 + 가는 테두리.
    // 상태는 오른쪽 위 알약 라벨의 점 색으로: 주황 = 업데이트·확인 실패, 검정 = 새로 설치, 회색 = 최신
    class Card : Control
    {
        public readonly AppInfo App;
        readonly Image icon;
        public readonly Pill Main = new Pill("실행", PillStyle.Filled), Second = new Pill("다시 설치", PillStyle.Outline), Page = new Pill("릴리스", PillStyle.Ghost);
        Color fill = Theme.Taupe, dot = Theme.Ash;
        bool outlined;
        string versions = "", stamp = "확인 중", note = "";

        public Card(AppInfo app)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            App = app;
            icon = Theme.AppIcon(app);
            Size = new Size(Theme.P(388), Theme.P(164));
            Margin = new Padding(0, 0, Theme.P(16), Theme.P(16));
            Controls.AddRange(new Control[] { Main, Second, Page });
        }

        // installed: null = 안 깔림, rel: null = 확인 전/실패
        public void Apply(string installed, Release rel, string err, bool needs, bool busy)
        {
            bool has = installed != null;
            fill = has ? Theme.Taupe : Theme.Eggshell;
            outlined = !has;
            versions = (has ? "설치 " + (installed == "?" ? "됨" : installed) : "설치 안 됨") + (rel != null ? "  ·  최신 " + rel.Ver : "");
            stamp = err != null ? "확인 실패" : rel == null ? "확인 중" : !has ? "새로 설치" : needs ? "업데이트" : "최신";
            dot = err != null ? Theme.Ember : rel == null ? Theme.Ash : !has ? Theme.Ink : needs ? Theme.Ember : Theme.Ash;
            note = err ?? "";

            if (!has) { Main.SetText("설치"); Main.Enabled = !busy && rel != null; Second.Visible = false; }
            else if (needs) { Main.SetText("업데이트"); Main.Enabled = !busy; Second.SetText("실행"); Second.Visible = true; Second.Enabled = true; }
            else { Main.SetText("실행"); Main.Enabled = true; Second.SetText("다시 설치"); Second.Visible = rel != null; Second.Enabled = !busy; }
            foreach (var p in new[] { Main, Second, Page }) { p.Under = fill; p.Invalidate(); }

            int pad = Theme.P(24), y = Height - Theme.P(20) - Main.Height;
            Main.Location = new Point(pad, y);
            Second.Location = new Point(Main.Right + Theme.P(8), y);
            Page.Location = new Point(Width - Theme.P(14) - Page.Width, y);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Eggshell);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), Theme.P(20)))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                if (outlined) using (var pen = new Pen(Theme.Stone, 1f)) g.DrawPath(pen, path);
            }
            int pad = Theme.P(24), side = Theme.P(48), left = pad + side + Theme.P(12);
            var box = new Rectangle(pad, Theme.P(20), side, side);
            if (icon != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(icon, box);
            }
            else   // 아이콘이 없는 앱: 첫 글자 타일
            {
                using (var path = Theme.Round(box, side / 4f))
                using (var b = new SolidBrush(Theme.Graphite)) g.FillPath(b, path);
                using (var f = new Font(Theme.Medium, 16f))
                    TextRenderer.DrawText(g, App.Name.Substring(0, 1), f, box, Theme.Eggshell, Theme.Graphite, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            // 이름·버전은 아이콘 오른쪽
            using (var f = new Font(Theme.Medium, 13f))
                TextRenderer.DrawText(g, App.Name, f, new Point(left, Theme.P(22)), Theme.Ink, fill, TextFormatFlags.NoPadding);
            using (var f = new Font(Theme.Sans, 9f))
                TextRenderer.DrawText(g, versions, f, new Point(left, Theme.P(50)), Theme.Smoke, fill, TextFormatFlags.NoPadding);
            if (note != "")
                using (var f = new Font(Theme.Sans, 8.5f))
                    TextRenderer.DrawText(g, note, f, new Rectangle(pad, Theme.P(78), Width - 2 * pad, Theme.P(18)), Theme.Graphite, fill, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            // 상태 라벨: 미색 알약 + 1px 테두리 + 색 점
            using (var f = new Font(Theme.Sans, 8.5f))
            {
                var sz = TextRenderer.MeasureText(stamp, f, Size.Empty, TextFormatFlags.NoPadding);
                int dd = Theme.P(7), h = Theme.P(26), w = sz.Width + dd + Theme.P(28);
                var r = new RectangleF(Width - Theme.P(18) - w, Theme.P(18), w, h);
                using (var path = Theme.Round(r, h / 2f))
                {
                    using (var b = new SolidBrush(Theme.Eggshell)) g.FillPath(b, path);
                    using (var pen = new Pen(Theme.Edge, 1f)) g.DrawPath(pen, path);
                }
                using (var b = new SolidBrush(dot)) g.FillEllipse(b, r.X + Theme.P(11), r.Y + (h - dd) / 2f, dd, dd);
                TextRenderer.DrawText(g, stamp, f, new Point((int)r.X + Theme.P(11) + dd + Theme.P(6), (int)(r.Y + (h - sz.Height) / 2f)), Theme.Graphite, Theme.Eggshell, TextFormatFlags.NoPadding);
            }
        }
    }

    class MainForm : Form
    {
        public bool RestartAfterUpdate;
        readonly FlowLayoutPanel grid = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Eggshell };
        readonly Panel header = new Panel { Dock = DockStyle.Top, BackColor = Theme.Eggshell };
        readonly Panel hairline = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Theme.Stone };
        readonly Pill allBtn = new Pill("모두 설치·업데이트", PillStyle.Filled);
        readonly Pill refreshBtn = new Pill("새로 확인", PillStyle.Outline);
        readonly Label status = new Label { Dock = DockStyle.Bottom, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, BackColor = Theme.Eggshell, ForeColor = Theme.Smoke };
        readonly Dictionary<AppInfo, Release> latest = new Dictionary<AppInfo, Release>();
        readonly Dictionary<AppInfo, string> errors = new Dictionary<AppInfo, string>();
        readonly List<Card> cards = new List<Card>();
        bool busy;
        string selfNote = "";   // 머리글에 보이는 런처 자체 업데이트 상태

        public MainForm()
        {
            using (var g = CreateGraphics()) Theme.S = g.DpiX / 96f;
            Text = App.Name + " v" + App.Version;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font(Theme.Sans, 10f);
            BackColor = Theme.Eggshell;
            AutoScaleMode = AutoScaleMode.None;
            int pad = Theme.P(24);
            ClientSize = new Size(Theme.P(388 * 2 + 16) + 2 * pad + SystemInformation.VerticalScrollBarWidth, Theme.P(760));
            MinimumSize = new Size(Theme.P(460), Theme.P(400));
            StartPosition = FormStartPosition.CenterScreen;

            header.Height = Theme.P(118);
            header.Paint += PaintHeader;
            header.Controls.AddRange(new Control[] { allBtn, refreshBtn });
            header.Resize += (s, e) => PlaceHeader();
            grid.Padding = new Padding(pad, Theme.P(4), 0, pad);
            status.Height = Theme.P(34);
            status.Padding = new Padding(pad, 0, 0, 0);
            status.Font = new Font(Theme.Sans, 9f);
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
            Controls.Add(hairline);
            Controls.Add(status);
            PlaceHeader();

            allBtn.Click += (s, e) => InstallAll();
            refreshBtn.Click += (s, e) => { CheckAll(); CheckSelfUpdate(); };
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
            refreshBtn.Location = new Point(allBtn.Left - Theme.P(8) - refreshBtn.Width, y);
            header.Invalidate();
        }

        void PaintHeader(object sender, PaintEventArgs e)
        {
            int pad = Theme.P(24);
            // 내장 글꼴은 GDI(TextRenderer)가 모르므로 GDI+ DrawString 으로 그린다
            e.Graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using (var f = new Font(Theme.Title, 26f))
                e.Graphics.DrawString("Du 런처", f, Brushes.Black, pad - Theme.P(2), Theme.P(20), StringFormat.GenericTypographic);
            using (var f = new Font(Theme.Sans, 9.5f))
                TextRenderer.DrawText(e.Graphics, "프로그램 " + Catalog.All.Length + "개 · v" + App.Version + " · 개발자 " + App.Author + (selfNote != "" ? " · " + selfNote : ""), f,
                    new Point(pad, Theme.P(76)), Theme.Smoke, Theme.Eggshell, TextFormatFlags.NoPadding);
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
                Updater.Found found = null;
                string note;
                try { found = Updater.Check(); note = found == null ? "런처 최신" : "런처 새 버전 v" + found.Ver; }
                catch { note = "런처 업데이트 확인 실패"; }   // 인터넷이 없거나 릴리스가 없을 때
                Post(() =>
                {
                    selfNote = note;
                    header.Invalidate();
                    if (found != null) OnSelfUpdate(found);
                });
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
