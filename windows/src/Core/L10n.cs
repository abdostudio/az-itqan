using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace AZItqan
{
    /// <summary>Interface language. Arabic is the source text; English / Saudi come from the shared JSON tables.
    /// Switching language or dialect relaunches the app so every static list picks it up.</summary>
    public static class Lang
    {
        public static string Code = "ar";      // "ar" | "en"
        public static string Dialect = "eg";   // "eg" | "sa"
        public static bool En { get { return Code == "en"; } }
        public static bool Saudi { get { return Dialect == "sa"; } }
        public static System.Windows.FlowDirection Dir { get { return En ? System.Windows.FlowDirection.LeftToRight : System.Windows.FlowDirection.RightToLeft; } }
        public static CultureInfo Culture { get { return En ? new CultureInfo("en-US") : new CultureInfo("ar-EG"); } }

        static Dictionary<string, string> en, sa;

        public static void Init()
        {
            var s = Kv.Open("settings");
            Code = s.Str("language", "ar");
            Dialect = s.Str("dialect", "eg");
            // test aid: AZ_LANG=en|sa|ar forces a language without touching the saved settings
            var force = Environment.GetEnvironmentVariable("AZ_LANG");
            if (force == "en") Code = "en"; else if (force == "sa") { Code = "ar"; Dialect = "sa"; } else if (force == "ar") { Code = "ar"; Dialect = "eg"; }
            if (En) { en = Load("strings.en.json"); Merge(en, Load("strings.win.en.json")); }
            else if (Saudi) { sa = Load("strings.sa.json"); Merge(sa, Load("strings.win.sa.json")); }
        }

        static void Merge(Dictionary<string, string> into, Dictionary<string, string> extra) { foreach (var kv in extra) into[kv.Key] = kv.Value; }

        static Dictionary<string, string> Load(string name)
        {
            var d = new Dictionary<string, string>();
            try
            {
                var o = Json.Parse(Res.Text(name)) as Dictionary<string, object>;
                if (o != null) foreach (var kv in o) d[kv.Key] = kv.Value as string ?? "";
            }
            catch { }
            return d;
        }

        public static string T(string s)
        {
            string v;
            if (En) return en != null && en.TryGetValue(s, out v) && v.Length > 0 ? v : s;
            if (Saudi) return sa != null && sa.TryGetValue(s, out v) && v.Length > 0 ? v : s;
            return s;
        }
    }

    public static class Res
    {
        public static string Text(string name)
        {
            using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var r = new StreamReader(st, Encoding.UTF8)) return r.ReadToEnd();
        }
        public static Stream Stream(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
    }

    /// <summary>Static helpers so call sites read like the macOS code: <c>T.tr("…")</c>.</summary>
    public static class L
    {
        /// <summary>Translate a fixed Arabic phrase.</summary>
        public static string tr(string s) { return Lang.T(s); }

        /// <summary>Translate a phrase with %@ slots, filled in order.</summary>
        public static string trf(string key, params object[] args)
        {
            string fmt = Lang.T(key);
            var sb = new StringBuilder();
            int i = 0, pos = 0;
            while (true)
            {
                int k = fmt.IndexOf("%@", pos, StringComparison.Ordinal);
                if (k < 0) break;
                sb.Append(fmt, pos, k - pos);
                if (i < args.Length) sb.Append(args[i]);
                i++; pos = k + 2;
            }
            sb.Append(fmt, pos, fmt.Length - pos);
            return sb.ToString();
        }
    }

    /// <summary>Number / time formatting (Arabic-Indic digits in Arabic, Latin in English).</summary>
    public static class AR
    {
        public static string Digits(string s)
        {
            if (Lang.En) return s;
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) sb.Append(c >= '0' && c <= '9' ? (char)('٠' + (c - '0')) : c);
            return sb.ToString();
        }
        public static string Num(int n) { return Digits(n.ToString(CultureInfo.InvariantCulture)); }
        public static string Num(double n, int dec = 0) { return Digits(n.ToString("F" + dec, CultureInfo.InvariantCulture)); }
        public static string Money(double v) { return Digits(Math.Round(v).ToString("#,##0", CultureInfo.InvariantCulture)).Replace(",", Lang.En ? "," : "٬"); }

        /// <summary>Clock time in the given zone: "٤:٣٠" or "٤:٣٠ م".</summary>
        public static string Time(DateTime utc, TimeZoneInfo tz, bool ampm = false)
        {
            var l = TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
            int h = l.Hour % 12; if (h == 0) h = 12;
            string s = h + ":" + l.Minute.ToString("00");
            if (ampm) s += " " + (l.Hour < 12 ? (Lang.En ? "AM" : "ص") : (Lang.En ? "PM" : "م"));
            return Digits(s);
        }
        public static string Time24(DateTime utc, TimeZoneInfo tz)
        {
            var l = TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
            return Digits(l.ToString("HH:mm", CultureInfo.InvariantCulture));
        }

        /// <summary>Short countdown: "٢٣ د" / "١:٠٥ س" / "٤٠ ث".</summary>
        public static string Countdown(double seconds)
        {
            int s = Math.Max(0, (int)Math.Ceiling(seconds));
            if (s >= 3600) return L.trf("%@:%@ س", Num(s / 3600), Digits((s % 3600 / 60).ToString("00")));
            if (s >= 60) return L.trf("%@ د", Num((int)Math.Ceiling(s / 60.0)));
            return L.trf("%@ ث", Num(s));
        }
        public static string Clock(double seconds)
        {
            int s = Math.Max(0, (int)Math.Ceiling(seconds));
            return Digits((s / 60).ToString("00") + ":" + (s % 60).ToString("00"));
        }
        public static string MonthYear(DateTime d)
        {
            return Lang.En ? d.ToString("MMMM yyyy", CultureInfo.InvariantCulture)
                           : Hijri.GregMonthNames[d.Month - 1] + " " + Num(d.Year);
        }
        public static string Weekday(DateTime local)
        {
            return Lang.En ? local.ToString("dddd", CultureInfo.InvariantCulture) : WeekdaysAr[(int)local.DayOfWeek];
        }
        public static readonly string[] WeekdaysAr = { "الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت" };
    }
}
