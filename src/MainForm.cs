using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DuLauncher
{
    class MainForm : Form
    {
        public bool RestartAfterUpdate;
        readonly ListView list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false };
        readonly Button runBtn = new Button { Text = "실행", AutoSize = true };
        readonly Button installBtn = new Button { Text = "설치 / 업데이트", AutoSize = true };
        readonly Button allBtn = new Button { Text = "모두 설치·업데이트", AutoSize = true };
        readonly Button refreshBtn = new Button { Text = "새로 확인", AutoSize = true };
        readonly Button pageBtn = new Button { Text = "릴리스 페이지", AutoSize = true };
        readonly Label status = new Label { Dock = DockStyle.Bottom, AutoSize = false, Height = 26, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(6, 0, 0, 0) };
        readonly Dictionary<AppInfo, Release> latest = new Dictionary<AppInfo, Release>();
        readonly Dictionary<AppInfo, string> errors = new Dictionary<AppInfo, string>();
        bool busy;

        static Font PickFont()
        {
            var have = new HashSet<string>(new InstalledFontCollection().Families.Select(f => f.Name));
            string name = new[] { "Pretendard", "Noto Sans KR", "맑은 고딕" }.FirstOrDefault(have.Contains) ?? SystemFonts.MessageBoxFont.Name;
            return new Font(name, 10f);
        }

        public MainForm()
        {
            Text = App.Name + " v" + App.Version + " — 개발자 " + App.Author;
            Font = PickFont();
            ClientSize = new Size(820, 440);
            StartPosition = FormStartPosition.CenterScreen;
            foreach (var c in new[] { "프로그램", "설치된 버전", "최신 버전", "상태" }) list.Columns.Add(c);
            list.Columns[0].Width = 230; list.Columns[1].Width = 110; list.Columns[2].Width = 110; list.Columns[3].Width = 330;
            foreach (var a in Catalog.All) list.Items.Add(new ListViewItem(new[] { a.Name, "", "", "" }) { Tag = a });

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(4) };
            bar.Controls.AddRange(new Control[] { runBtn, installBtn, allBtn, refreshBtn, pageBtn });
            Controls.Add(list);
            Controls.Add(bar);
            Controls.Add(status);

            runBtn.Click += (s, e) => RunSelected();
            list.DoubleClick += (s, e) => RunSelected();
            list.SelectedIndexChanged += (s, e) => UpdateButtons();
            installBtn.Click += (s, e) => { var a = Selected(); if (a != null) InstallMany(new List<AppInfo> { a }); };
            allBtn.Click += (s, e) => InstallAll();
            refreshBtn.Click += (s, e) => CheckAll();
            pageBtn.Click += (s, e) =>
            {
                var a = Selected();
                if (a != null) Process.Start(latest.ContainsKey(a) ? latest[a].Page : "https://github.com/" + a.Repo + "/releases");
            };
            Shown += (s, e) => { CheckAll(); CheckSelfUpdate(); };
            FormClosing += (s, e) =>
            {
                if (busy && MessageBox.Show(this, "설치 중입니다. 그래도 닫을까요?", App.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    e.Cancel = true;
            };
        }

        AppInfo Selected() { return list.SelectedItems.Count == 0 ? null : (AppInfo)list.SelectedItems[0].Tag; }

        void Post(Action a) { if (!IsDisposed) BeginInvoke(a); }

        // 업데이트가 필요하면 true (안 깔렸거나 최신보다 낮음)
        bool Needs(AppInfo a)
        {
            if (!latest.ContainsKey(a)) return false;
            string v = a.InstalledVersion();
            return v == null || (v != "?" && Updater.IsNewer(latest[a].Ver, v));
        }

        void RefreshRow(ListViewItem it)
        {
            var a = (AppInfo)it.Tag;
            string v = a.InstalledVersion();
            it.SubItems[1].Text = v == null ? "-" : v == "?" ? "설치됨" : v;
            it.SubItems[2].Text = latest.ContainsKey(a) ? latest[a].Ver : "";
            it.SubItems[3].Text = errors.ContainsKey(a) ? "확인 실패: " + errors[a]
                : !latest.ContainsKey(a) ? "확인 중…"
                : v == null ? "설치 안 됨"
                : Needs(a) ? "업데이트 있음"
                : "최신";
            it.ForeColor = errors.ContainsKey(a) ? Color.Firebrick : Needs(a) ? Color.RoyalBlue : SystemColors.WindowText;
        }

        void RefreshAll() { foreach (ListViewItem it in list.Items) RefreshRow(it); UpdateButtons(); }

        void UpdateButtons()
        {
            var a = Selected();
            runBtn.Enabled = a != null && a.InstalledVersion() != null;
            installBtn.Enabled = !busy && a != null && latest.ContainsKey(a);
            installBtn.Text = a != null && a.InstalledVersion() != null ? "업데이트 / 다시 설치" : "설치";
            allBtn.Enabled = refreshBtn.Enabled = !busy;
            pageBtn.Enabled = a != null;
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

        void RunSelected()
        {
            var a = Selected();
            if (a == null || a.InstalledVersion() == null) return;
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
            busy = true; UpdateButtons();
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
