using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace AZItqan
{
    /// <summary>Checks GitHub Releases once a day (version-windows.json) and swaps the app folder via a tiny .cmd step.</summary>
    public sealed class UpdateChecker
    {
        public const string Feed = "https://github.com/abdostudio/az-itqan/releases/latest/download/version-windows.json";
        public static readonly UpdateChecker I = new UpdateChecker();
        public class Release { public string Version, Url, Notes; }

        public Release Latest { get; private set; }
        public string Status { get; private set; } = "";
        public event Action<Release> Available;
        public event Action StatusChanged;
        public static string Current { get { var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version; return v.Major + "." + v.Minor + "." + v.Build; } }

        readonly Kv st = Kv.Open("state");
        System.Windows.Threading.DispatcherTimer timer;

        public void Start()
        {
            var first = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            first.Tick += (s, e) => { first.Stop(); Check(false); };
            first.Start();
            timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromHours(6) };
            timer.Tick += (s, e) => Check(false);
            timer.Start();
        }

        void SetStatus(string s) { Status = s; var c = StatusChanged; if (c != null) c(); }

        public void Check(bool manual)
        {
            double last = st.Dbl("update.lastCheck"), nowS = (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
            if (!manual && nowS - last < 20 * 3600) return;
            st.Set("update.lastCheck", nowS);
            SetStatus(L.tr("بنشيّك…"));
            var disp = System.Windows.Application.Current.Dispatcher;
            Task.Run(() =>
            {
                string body = null;
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
                    using (var wc = new WebClient { Encoding = Encoding.UTF8 })
                    {
                        wc.Headers["User-Agent"] = "AZ-Itqan-Windows/" + Current;
                        wc.Headers["Cache-Control"] = "no-cache";
                        body = wc.DownloadString(Feed);
                    }
                }
                catch { }
                disp.BeginInvoke(new Action(() =>
                {
                    try
                    {
                        var d = body == null ? null : Json.Dict(Json.Parse(body));
                        if (d == null || !d.ContainsKey("version")) { SetStatus(L.tr("مقدرناش نوصل لسيرفر التحديثات")); return; }
                        var r = new Release { Version = Json.S(d["version"]), Url = d.ContainsKey("url") ? Json.S(d["url"]) : "", Notes = d.ContainsKey("notes") ? Json.S(d["notes"]) : "" };
                        if (IsNewer(r.Version, Current))
                        {
                            Latest = r; SetStatus(L.trf("فيه نسخة جديدة: %@", r.Version));
                            string key = "update.alerted." + r.Version; double la = st.Dbl(key);
                            if (manual || nowS - la > 20 * 3600) { st.Set(key, nowS); var a = Available; if (a != null) a(r); }
                        }
                        else { Latest = null; SetStatus(L.tr("إنت على آخر نسخة ✓")); }
                    }
                    catch { SetStatus(L.tr("مقدرناش نوصل لسيرفر التحديثات")); }
                }));
            });
        }

        public static bool IsNewer(string a, string b)
        {
            var pa = a.Split('.').Select(x => { int n; return int.TryParse(x, out n) ? n : 0; }).ToArray();
            var pb = b.Split('.').Select(x => { int n; return int.TryParse(x, out n) ? n : 0; }).ToArray();
            for (int i = 0; i < Math.Max(pa.Length, pb.Length); i++)
            {
                int x = i < pa.Length ? pa[i] : 0, y = i < pb.Length ? pb[i] : 0;
                if (x != y) return x > y;
            }
            return false;
        }

        /// <summary>Downloads the zip, extracts it and lets update.cmd replace the app folder after this process exits, then relaunches.</summary>
        public void DownloadAndInstall(Action<string> progress, Action failed)
        {
            var r = Latest; if (r == null || string.IsNullOrEmpty(r.Url)) { if (failed != null) failed(); return; }
            var disp = System.Windows.Application.Current.Dispatcher;
            Task.Run(() =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                    string tmp = Path.Combine(Path.GetTempPath(), "AZItqan-update");
                    if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                    Directory.CreateDirectory(tmp);
                    string zip = Path.Combine(tmp, "update.zip");
                    using (var wc = new WebClient()) { wc.Headers["User-Agent"] = "AZ-Itqan-Windows/" + Current; wc.DownloadFile(r.Url, zip); }
                    string ex = Path.Combine(tmp, "x");
                    ZipFile.ExtractToDirectory(zip, ex);
                    var exe = Directory.GetFiles(ex, "AZ Itqan.exe", SearchOption.AllDirectories).FirstOrDefault();
                    if (exe == null) throw new FileNotFoundException();
                    string src = Path.GetDirectoryName(exe);
                    string app = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
                    string cmd = Path.Combine(tmp, "update.cmd");
                    var sb = new StringBuilder();
                    sb.AppendLine("@echo off");
                    sb.AppendLine("set n=0");
                    sb.AppendLine(":wait");
                    sb.AppendLine("set /a n+=1");
                    sb.AppendLine("tasklist /FI \"IMAGENAME eq AZ Itqan.exe\" 2>nul | find /I \"AZ Itqan.exe\" >nul");
                    sb.AppendLine("if %errorlevel%==0 if %n% LSS 30 (timeout /t 1 /nobreak >nul & goto wait)");
                    sb.AppendLine("xcopy /E /Y /I /Q \"" + src + "\\*\" \"" + app + "\\\" >nul");
                    sb.AppendLine("start \"\" \"" + app + "\\AZ Itqan.exe\"");
                    File.WriteAllText(cmd, sb.ToString(), Encoding.Default);
                    disp.BeginInvoke(new Action(() =>
                    {
                        Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + cmd + "\"") { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
                        System.Windows.Application.Current.Shutdown();
                    }));
                }
                catch { disp.BeginInvoke(new Action(() => { if (failed != null) failed(); })); }
            });
        }
    }
}
