// 앱 목록과 설치·실행. 앱을 새로 만들면 Catalog.All 에 한 줄 추가한다.
// 릴리스 파일 형태 3가지:
//   Exe   — exe 하나 (RSP·매크로·Cremaker): <Du 폴더>\<앱>\<exe> 에 둔다
//   Zip   — exe 가 든 폴더를 묶은 zip (DataLab·XRD·안길·LCR·PDF): 풀어서 exe 가 있던 폴더 내용을 <Du 폴더>\<앱> 에 덮어쓴다
//   Setup — 앱 자체 설치 프로그램 (PSA·빛길·소리지기·원소함량): 조용히 설치 모드로 실행한다
// 받은 파일은 GitHub 가 알려 주는 SHA256(digest, 없으면 <파일>.sha256)과 맞을 때만 쓴다.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DuLauncher
{
    enum Kind { Exe, Zip, Setup }

    class AppInfo
    {
        public string Name, Repo, Asset, DefaultExe, SetupArgs, UninstallKey, SetupKey;
        public Kind Kind;

        // 빛길·소리지기·이음길은 설치할 때 "모든 사용자"나 다른 폴더를 고를 수 있어 설치 프로그램이 적어 둔 위치를 먼저 본다
        public string ExePath
        {
            get
            {
                if (SetupKey == null) return DefaultExe;
                return Catalog.Locate(new[] { InstallDir(RegistryHive.CurrentUser), InstallDir(RegistryHive.LocalMachine) }, DefaultExe);
            }
        }

        string InstallDir(RegistryHive hive)
        {
            using (var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
            using (var k = root.OpenSubKey(@"Software\" + SetupKey))
                return k == null ? null : k.GetValue("InstallLocation") as string;
        }

        // 이 PC에 깔린 버전. 없으면 null, 깔렸지만 버전을 모르면 "?"
        public string InstalledVersion()
        {
            if (!File.Exists(ExePath)) return null;
            string v = FileVersionInfo.GetVersionInfo(ExePath).FileVersion;
            if (string.IsNullOrEmpty(v) && UninstallKey != null)
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + UninstallKey))
                    if (k != null) v = k.GetValue("DisplayVersion") as string;
            return string.IsNullOrEmpty(v) ? "?" : Catalog.Short(v);
        }

        public bool Running()
        {
            string name = Path.GetFileNameWithoutExtension(ExePath);
            foreach (var p in Process.GetProcessesByName(name))
                try { if (string.Equals(p.MainModule.FileName, ExePath, StringComparison.OrdinalIgnoreCase)) return true; }
                catch (Exception) { return true; }   // 경로를 못 읽으면 안전하게 실행 중으로 본다
            return false;
        }
    }

    class Release
    {
        public string Ver, Url, Sha, ShaUrl, Page;
    }

    static class Catalog
    {
        static readonly string Programs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
        public static readonly string DuDir = Path.Combine(Programs, "Du");

        static AppInfo A(string name, string repo, Kind kind, string asset, string exePath, string setupArgs = null, string uninstallKey = null, string setupKey = null)
        {
            return new AppInfo { Name = name, Repo = "Dubitnarae/" + repo, Kind = kind, Asset = asset,
                DefaultExe = Path.IsPathRooted(exePath) ? exePath : Path.Combine(DuDir, exePath), SetupArgs = setupArgs, UninstallKey = uninstallKey, SetupKey = setupKey };
        }

        // 적힌 폴더 중 exe 가 실제로 있는 첫 곳, 없으면 기본 위치
        public static string Locate(string[] dirs, string defaultExe)
        {
            return dirs.Where(d => !string.IsNullOrEmpty(d)).Select(d => Path.Combine(d, Path.GetFileName(defaultExe))).FirstOrDefault(File.Exists) ?? defaultExe;
        }

        // setupKey 는 electron-builder 가 appId 로 만드는 GUID (appId 를 바꾸면 달라진다)
        public static readonly AppInfo[] All =
        {
            A("원소 함량 계산기", "elemcalc", Kind.Setup, @"^elemcalc_v[\d.]+_setup\.zip$", Path.Combine(Programs, @"원소함량계산기\원소함량계산기.exe")),
            A("빛알 PSA", "PSA_Viewer", Kind.Setup, @"^PSA_Viewer_Setup\.exe$", Path.Combine(Programs, @"PSA_Viewer\PSA_Viewer.exe"),
                "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART", "{4640EAF6-8F6C-4161-8DF9-BB79E1480695}_is1"),
            A("XRD 비정질 판정 도우미", "xrd-amorph-checker", Kind.Zip, @"^XRD_Checker_v[\d.]+\.zip$", @"XRD_Checker\XRD_Checker.exe"),
            A("DataLab", "DataLab", Kind.Zip, @"^DataLab_v[\d.]+\.zip$", @"DataLab\DataLab.exe"),
            A("LCR Logger", "LCR_Logger", Kind.Zip, @"^LCR_Logger_v[\d.]+\.zip$", @"LCR_Logger\LCR_Logger.exe"),
            A("Du Toolkit", "Du_Toolkit", Kind.Zip, @"^Du_Toolkit_v[\d.]+\.zip$", @"Du_Toolkit\Du_Toolkit.exe"),   // v1.x 이름 PDF_Toolkit — 앱이 업데이트할 때 Du\Du_Toolkit 으로 옮겨 감
            A("RSP Logger", "RSP_Logger", Kind.Exe, @"^RSP_Logger\.exe$", @"RSP_Logger\RSP_Logger.exe"),
            A("키보드·마우스 매크로", "Key_Macro", Kind.Exe, @"^Key_Macro\.exe$", @"Key_Macro\Key_Macro.exe"),
            A("Cremaker Control", "Cremaker_Control", Kind.Exe, @"^Cremaker_Control\.exe$", @"Cremaker_Control\Cremaker_Control.exe"),
            A("안길 브라우저", "secure_browser", Kind.Zip, @"^YD_Browser_v[\d.]+\.zip$", @"YD_Browser\YD_Browser.exe"),   // v2.8까지 이름 YD Browser — 파일 이름은 그대로
            A("빛길", "bitgil", Kind.Setup, @"^bitgil-setup-[\d.]+\.exe$", Path.Combine(Programs, @"bitgil\빛길.exe"), "/S", setupKey: "0e3c0e7f-026f-53f7-bab1-85c644451c94"),
            A("소리지기", "sorijigi", Kind.Setup, @"^sorijigi-setup-[\d.]+\.exe$", Path.Combine(Programs, @"sorijigi\소리지기.exe"), "/S", setupKey: "e50b123a-b823-51e7-b2d6-323851f12169"),
            A("이음길", "ieumgil", Kind.Setup, @"^ieumgil-setup-[\d.]+\.exe$", Path.Combine(Programs, @"ieumgil\이음길.exe"), "/S", setupKey: "d8849924-461d-5060-ae20-cf0609d92dd9"),
        };

        // "3.0.0.0" → "3.0.0", "v1.36" → "1.36" (표시용. 크기 비교는 Updater.IsNewer)
        public static string Short(string v)
        {
            var parts = Regex.Matches(v, "[0-9]+").Cast<Match>().Select(m => m.Value).ToList();
            if (parts.Count == 4 && parts[3] == "0") parts.RemoveAt(3);   // 파일 버전의 4번째 자리
            return parts.Count == 0 ? v : string.Join(".", parts);
        }

        static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
            var wc = new WebClient { Encoding = Encoding.UTF8 };
            wc.Headers[HttpRequestHeader.UserAgent] = "Du_Launcher/" + App.Version;
            return wc;
        }

        // 최신 릴리스 정보. 맞는 파일이 없으면 예외.
        public static Release Latest(AppInfo app)
        {
            return Parse(LatestJson(app.Repo), app.Asset);
        }

        static readonly string CacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Du_Launcher", "github_cache");

        // GitHub API releases/latest 답(JSON). API 는 토큰 없이 시간당 60번이라(304 답도 셈) 답을 저장해 두고,
        // 최신 태그는 한도 없는 웹 주소(github.com/<repo>/releases/latest 가 넘겨 주는 곳)로만 본다 — 태그가 같으면 저장한 답.
        // shortcut: 같은 태그에서 파일만 바꿔 올리면 못 알아챈다, 그렇게 올릴 일이 생기면 저장 시각으로도 만료시킬 것.
        // API 가 한도에 걸려도(403·429) 저장한 답을 쓴다.
        public static string LatestJson(string repo)
        {
            string file = Path.Combine(CacheDir, repo.Replace('/', '_') + ".json");
            string cached = null;
            try { if (File.Exists(file)) cached = File.ReadAllText(file, Encoding.UTF8); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (cached != null)
            {
                string tag = null;
                try { tag = WebLatestTag(repo); }
                catch (WebException) { }   // 웹 주소가 안 되면 API 로
                if (tag != null && tag == TagOf(cached)) return cached;
            }
            try
            {
                string json;
                using (var wc = Client()) json = wc.DownloadString("https://api.github.com/repos/" + repo + "/releases/latest");
                try { Directory.CreateDirectory(CacheDir); File.WriteAllText(file, json, new UTF8Encoding(false)); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                return json;
            }
            catch (WebException e)
            {
                var resp = e.Response as HttpWebResponse;
                int code = resp == null ? 0 : (int)resp.StatusCode;
                if (cached != null && (code == 403 || code == 429)) return cached;
                throw;
            }
        }

        public static string TagOf(string json)
        {
            var m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        // github.com/<repo>/releases/latest → 302 .../releases/tag/<태그>. 모르면 null.
        static string WebLatestTag(string repo)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
            var req = (HttpWebRequest)WebRequest.Create("https://github.com/" + repo + "/releases/latest");
            req.Method = "HEAD";
            req.AllowAutoRedirect = false;
            req.UserAgent = "Du_Launcher/" + App.Version;
            req.Timeout = 15000;
            using (var resp = (HttpWebResponse)req.GetResponse())
            {
                string loc = resp.Headers[HttpResponseHeader.Location] ?? "";
                int i = loc.LastIndexOf("/tag/");
                return i < 0 ? null : Uri.UnescapeDataString(loc.Substring(i + 5));
            }
        }

        public static Release Parse(string json, string assetPattern)
        {
            var rel = (Dictionary<string, object>)new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(json);
            var r = new Release { Ver = Short((rel["tag_name"] as string) ?? ""), Page = rel["html_url"] as string };
            var assets = ((object[])rel["assets"]).OfType<Dictionary<string, object>>().ToList();
            foreach (var a in assets)
            {
                string name = a["name"] as string;
                if (name == null || !Regex.IsMatch(name, assetPattern)) continue;
                r.Url = a["browser_download_url"] as string;
                object d;
                if (a.TryGetValue("digest", out d) && d is string && ((string)d).StartsWith("sha256:")) r.Sha = ((string)d).Substring(7);
                var shaFile = assets.FirstOrDefault(x => (x["name"] as string) == name + ".sha256");
                if (shaFile != null) r.ShaUrl = shaFile["browser_download_url"] as string;
            }
            if (r.Url == null) throw new InvalidDataException("최신 릴리스에 설치 파일이 없습니다.");
            return r;
        }

        static byte[] Download(Release r)
        {
            byte[] data;
            string sha = r.Sha;
            using (var wc = Client())
            {
                data = wc.DownloadData(r.Url);
                if (sha == null && r.ShaUrl != null) sha = Encoding.ASCII.GetString(wc.DownloadData(r.ShaUrl));
            }
            if (sha == null) throw new InvalidDataException("SHA256 정보가 없어 설치하지 않았습니다.");
            if (!Updater.Verified(data, sha)) throw new InvalidDataException("내려받은 파일의 SHA256이 맞지 않아 설치하지 않았습니다(파일 깨짐).");
            return data;
        }

        // 설치 또는 업데이트. 실패는 예외(메시지는 사용자에게 그대로 보여 준다).
        public static void Install(AppInfo app, Release r)
        {
            if (app.Running()) throw new InvalidOperationException(app.Name + " 이(가) 켜져 있습니다. 먼저 닫아 주세요.");
            byte[] data = Download(r);
            string tmp = Path.Combine(Path.GetTempPath(), "Du_Launcher_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                if (app.Kind == Kind.Exe)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(app.ExePath));
                    string neu = app.ExePath + ".new";
                    File.WriteAllBytes(neu, data);
                    if (File.Exists(app.ExePath)) File.Replace(neu, app.ExePath, null);
                    else File.Move(neu, app.ExePath);
                }
                else if (app.Kind == Kind.Zip)
                {
                    string src = Unzip(data, tmp, Path.GetFileName(app.ExePath));
                    // PyInstaller 의 _internal 은 프로그램 파일뿐 — 옛 버전 파일(예: 옛 dist-info)이 남으면 앱이 옛 버전으로 보이므로 통째로 바꾼다
                    string oldInternal = Path.Combine(Path.GetDirectoryName(app.ExePath), "_internal");
                    if (Directory.Exists(Path.Combine(src, "_internal")) && Directory.Exists(oldInternal)) Directory.Delete(oldInternal, true);
                    CopyOver(src, Path.GetDirectoryName(app.ExePath));   // 덮어쓰기만 한다 — 앱 폴더에 있는 사용자 파일은 지우지 않는다
                }
                else if (r.Url.EndsWith(".zip"))   // 원소함량: zip 안의 install.ps1 이 설치한다
                {
                    Unzip(data, tmp, "install.ps1");
                    Run("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + Directory.GetFiles(tmp, "install.ps1", SearchOption.AllDirectories)[0] + "\" -Silent");
                }
                else
                {
                    string setup = Path.Combine(tmp, Path.GetFileName(new Uri(r.Url).LocalPath));
                    File.WriteAllBytes(setup, data);
                    Run(setup, app.SetupArgs);
                }
            }
            finally { try { Directory.Delete(tmp, true); } catch (Exception) { } }
            if (!File.Exists(app.ExePath)) throw new InvalidDataException("설치가 끝났는데 실행 파일이 없습니다:\n" + app.ExePath);
            // "모든 사용자" 설치는 관리자 권한 창에서 거절해도 설치 프로그램이 성공으로 끝난다
            if (app.SetupKey != null && Updater.IsNewer(r.Ver, app.InstalledVersion()))
                throw new InvalidOperationException("버전이 바뀌지 않았습니다. 관리자 권한을 묻는 창이 나오면 [예]를 눌러 주세요.");
        }

        static void Run(string file, string args)
        {
            using (var p = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true }))
            {
                if (!p.WaitForExit(10 * 60 * 1000)) throw new TimeoutException("설치 프로그램이 10분 넘게 끝나지 않습니다.");
                if (p.ExitCode != 0) throw new InvalidOperationException("설치 프로그램이 실패했습니다 (종료 코드 " + p.ExitCode + ").");
            }
        }

        // zip 을 tmp 에 풀고, 찾는 파일이 든 폴더를 돌려준다
        public static string Unzip(byte[] data, string tmp, string lookFor)
        {
            string zip = Path.Combine(tmp, "dl.zip"), dir = Path.Combine(tmp, "x");
            Directory.CreateDirectory(tmp);
            File.WriteAllBytes(zip, data);
            ZipFile.ExtractToDirectory(zip, dir, Encoding.UTF8);   // 한글 파일 이름
            string hit = Directory.GetFiles(dir, lookFor, SearchOption.AllDirectories).FirstOrDefault();
            if (hit == null) throw new InvalidDataException("zip 안에 " + lookFor + " 이(가) 없습니다.");
            return Path.GetDirectoryName(hit);
        }

        public static void CopyOver(string src, string dst)
        {
            foreach (string d in Directory.GetDirectories(src, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(dst, d.Substring(src.Length + 1)));
            Directory.CreateDirectory(dst);
            foreach (string f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
                File.Copy(f, Path.Combine(dst, f.Substring(src.Length + 1)), true);
        }

        public static void Launch(AppInfo app)
        {
            Process.Start(new ProcessStartInfo(app.ExePath) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(app.ExePath) });
        }
    }
}
