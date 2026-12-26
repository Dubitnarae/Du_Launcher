// Du 런처 — Du_App 프로그램들을 한 창에서 실행·설치·업데이트. 자체 시험: Du_Launcher.exe --selftest (빌드 때 실행)

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Du 런처")]
[assembly: System.Reflection.AssemblyProduct("Du 런처")]
[assembly: System.Reflection.AssemblyCompany("KIM YEONGDO")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 KIM YEONGDO")]
[assembly: System.Reflection.AssemblyVersion("0.4.6.0")]
[assembly: System.Reflection.AssemblyFileVersion("0.4.6.0")]

namespace DuLauncher
{
    static class App
    {
        public const string Name = "Du 런처";
        public const string Author = "KIM YEONGDO";
        public const string Repo = "Dubitnarae/Du_Launcher";   // 자동 업데이트가 릴리스를 확인하는 저장소(공개여야 함)

        public static string Version
        {
            get { var v = typeof(App).Assembly.GetName().Version; return v.Major + "." + v.Minor + "." + v.Build; }
        }
    }

    static class Program
    {
        [STAThread]
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        static int Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch (Exception) { }   // 고배율 화면에서 흐리지 않게 (그리기는 Theme.S 로 맞춘다)
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Contains("--selftest")) return SelfTest.Run();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => MessageBox.Show(e.Exception.ToString(), App.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Updater.CleanupOld();
            var win = new MainForm();
            Application.Run(win);
            if (win.RestartAfterUpdate)
                Process.Start(new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = false });
            return 0;
        }
    }

    // 자체 시험 — 실패하면 build.ps1 이 빌드를 막는다
    static class SelfTest
    {
        static int fails;
        static readonly StringBuilder log = new StringBuilder();

        static void Check(bool ok, string what)
        {
            if (!ok) fails++;
            log.AppendLine((ok ? "  ok   " : "  FAIL ") + what);
        }

        static bool Throws(Action a)
        {
            try { a(); return false; }
            catch (Exception) { return true; }
        }

        public static int Run()
        {
            Check(Catalog.Short("3.0.0.0") == "3.0.0" && Catalog.Short("0.2.0.0") == "0.2.0" && Catalog.Short("v1.36") == "1.36", "버전 줄이기");
            Check(Updater.IsNewer("0.8.1", "0.8.0") && !Updater.IsNewer("3.0", "3.0.0.0") && Updater.IsNewer("1.36", "1.9"), "버전 비교");

            const string rel = "{\"tag_name\":\"v1.36\",\"html_url\":\"https://x/r\",\"assets\":[" +
                "{\"name\":\"LCR_Logger_v1.36.zip\",\"browser_download_url\":\"https://x/a.zip\",\"digest\":\"sha256:abc\"}," +
                "{\"name\":\"RSP_Logger.exe\",\"browser_download_url\":\"https://x/r.exe\",\"digest\":null}," +
                "{\"name\":\"RSP_Logger.exe.sha256\",\"browser_download_url\":\"https://x/r.sha\"}]}";
            var r = Catalog.Parse(rel, @"^LCR_Logger_v[\d.]+\.zip$");
            Check(r.Ver == "1.36" && r.Url == "https://x/a.zip" && r.Sha == "abc" && r.ShaUrl == null, "릴리스 읽기: digest");
            r = Catalog.Parse(rel, @"^RSP_Logger\.exe$");
            Check(r.Sha == null && r.ShaUrl == "https://x/r.sha", "릴리스 읽기: .sha256 파일");
            Check(Throws(() => Catalog.Parse(rel, @"^없음\.exe$")), "릴리스 읽기: 파일 없으면 오류");

            Check(Catalog.TagOf(rel) == "v1.36" && Catalog.TagOf("{\"tag_name\" : \"v2.2.1\"}") == "v2.2.1" && Catalog.TagOf("{}") == null, "저장한 답의 태그 읽기");

            byte[] data = Encoding.ASCII.GetBytes("hello");
            const string h = "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824";
            Check(Updater.Verified(data, h) && Updater.Verified(data, h.ToUpper() + "  hello.txt") && !Updater.Verified(data, "00" + h.Substring(2)), "SHA256 검사");

            // zip 풀기·덮어쓰기: 사용자 파일은 남고, 프로그램 파일은 새것으로
            string tmp = Path.Combine(Path.GetTempPath(), "Du_Launcher_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                string src = Path.Combine(tmp, "src", "앱"), dst = Path.Combine(tmp, "dst");
                Directory.CreateDirectory(Path.Combine(src, "_internal"));
                File.WriteAllText(Path.Combine(src, "앱.exe"), "new");
                File.WriteAllText(Path.Combine(src, "_internal", "lib.dll"), "lib");
                string zip = Path.Combine(tmp, "t.zip");
                System.IO.Compression.ZipFile.CreateFromDirectory(Path.Combine(tmp, "src"), zip);
                Directory.CreateDirectory(dst);
                File.WriteAllText(Path.Combine(dst, "앱.exe"), "old");
                File.WriteAllText(Path.Combine(dst, "설정.json"), "mine");
                string work = Path.Combine(tmp, "w");
                Directory.CreateDirectory(work);
                string found = Catalog.Unzip(File.ReadAllBytes(zip), work, "앱.exe");
                Catalog.CopyOver(found, dst);
                Check(File.ReadAllText(Path.Combine(dst, "앱.exe")) == "new" && File.Exists(Path.Combine(dst, "_internal", "lib.dll"))
                    && File.ReadAllText(Path.Combine(dst, "설정.json")) == "mine", "zip 풀어 덮어쓰기(한글 이름, 사용자 파일 유지)");
                Check(Throws(() => Catalog.Unzip(File.ReadAllBytes(zip), Path.Combine(tmp, "w2"), "없음.exe")), "zip 에 exe 없으면 오류");

                string def = Path.Combine(tmp, "기본", "앱.exe"), all = Path.Combine(dst, "앱.exe");
                Check(Catalog.Locate(new[] { null, dst }, def) == all && Catalog.Locate(new[] { Path.Combine(tmp, "지워짐"), dst }, def) == all
                    && Catalog.Locate(new[] { src, dst }, def) == Path.Combine(src, "앱.exe") && Catalog.Locate(new string[] { null, null }, def) == def, "설치 위치 찾기(나만 → 모든 사용자 → 기본)");
            }
            finally { try { Directory.Delete(tmp, true); } catch (Exception) { } }

            Check(Theme.Title.Name == "DuLauncherTitle", "제목 글꼴 내장");
            Check(Catalog.All.Count(a => Theme.AppIcon(a) != null) == 11, "앱 아이콘 11개 내장(RSP·매크로는 아이콘 없음)");
            Check(Catalog.All.Length == 13 && Catalog.All.Select(a => a.Name).Distinct().Count() == 13, "앱 목록 13개");
            log.AppendLine(fails == 0 ? "ALL OK" : fails + " FAIL");
            using (var o = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false))) o.Write(log.ToString());
            return fails == 0 ? 0 : 1;
        }
    }
}
