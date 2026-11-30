using System;
using System.Collections.Generic;
using System.Linq;

namespace AZItqan
{
    public class Msg
    {
        public string Text, Source;
        public Msg(string text, string source = null) { Text = text; Source = string.IsNullOrEmpty(source) ? null : source; }
        public string Line { get { return Text + (Source != null ? " — " + Source : ""); } }
    }

    /// <summary>Content tables loaded from the shared content.json (exported from the Mac app). Strings pass through tr().</summary>
    public static class Content
    {
        public static readonly Dictionary<string, object> Root = Json.Dict(Json.Parse(Res.Text("content.json")));

        static List<Msg> Msgs(object list)
        {
            return Json.List(list).Select(o => { var d = Json.Dict(o); return new Msg(L.tr(Json.S(d["text"])), d.ContainsKey("source") ? L.tr(Json.S(d["source"])) : null); }).ToList();
        }
        static List<string> Strs(object list) { return Json.List(list).Select(o => L.tr(Json.S(o))).ToList(); }
        static Dictionary<string, object> D(string k) { return Json.Dict(Root[k]); }

        // Motivation
        public static readonly Dictionary<Prayer, List<string>> Headlines = new Dictionary<Prayer, List<string>>();
        public static readonly Dictionary<Prayer, List<Msg>> ByPrayer = new Dictionary<Prayer, List<Msg>>();
        public static List<string> FridayHeadlines; public static List<Msg> General, Friday;
        // Adhkar & duas
        public static List<Msg> Reminders, Dhikr, Duas, PalestineDuas, PalestineItems, UmmahDuas, RahimHadith;
        public static List<string> Tasbih, RahimIdeas, BuddyMessages, BuddyMotivation;
        public static List<GuideTip> GuideTips;
        public static List<KeyValuePair<string, int>> ShortSurahs;

        static Content()
        {
            var mot = D("motivation");
            General = Msgs(mot["general"]); Friday = Msgs(mot["friday"]); FridayHeadlines = Strs(mot["fridayHeadlines"]);
            foreach (var kv in Json.Dict(mot["headlines"])) Headlines[Prayers.FromKey(kv.Key)] = Strs(kv.Value);
            foreach (var kv in Json.Dict(mot["byPrayer"])) ByPrayer[Prayers.FromKey(kv.Key)] = Msgs(kv.Value);
            var ad = D("adhkar");
            Reminders = Msgs(ad["reminders"]); Dhikr = Msgs(ad["dhikr"]); Duas = Msgs(ad["duas"]); Tasbih = Strs(ad["tasbih"]);
            var pal = D("palestine"); PalestineDuas = Msgs(pal["duas"]); PalestineItems = Msgs(pal["items"]);
            UmmahDuas = Msgs(D("ummah")["duas"]);
            var rh = D("rahim"); RahimHadith = Msgs(rh["hadith"]); RahimIdeas = Strs(rh["ideas"]);
            var b = D("buddy"); BuddyMessages = Json.List(b["messages"]).Select(o => Json.S(o)).ToList(); BuddyMotivation = Json.List(b["motivation"]).Select(o => Json.S(o)).ToList();
            GuideTips = Json.List(Root["prayerGuide"]).Select(o => { var d = Json.Dict(o); return new GuideTip { Title = L.tr(Json.S(d["title"])), Tip = L.tr(Json.S(d["tip"])), Source = L.tr(Json.S(d["source"])) }; }).ToList();
            ShortSurahs = Json.List(Root["shortSurahs"]).Select(o => { var d = Json.Dict(o); return new KeyValuePair<string, int>(Json.S(d["name"]), Json.I(d["ayat"])); }).ToList();
        }
        public static int Ayat(string surah) { var k = ShortSurahs.FirstOrDefault(s => s.Key == surah); return k.Key == null ? 0 : k.Value; }
        public static string SurahDisplay(string name) { return Lang.En && name == "العصر" ? "Al-'Asr" : L.tr(name); }
        public static readonly string[] SurahChips = { "الإخلاص", "الفلق", "الناس", "الكوثر", "العصر", "النصر", "الكافرون", "الفيل", "قريش", "الماعون", "الضحى", "الشرح" };

        /// <summary>A line item of the post-prayer adhkar (drops out of the island).</summary>
        public class DhikrLine
        {
            public List<string> Phrases; public int Times = 1; public string Badge; public List<int> Counts;
        }
        static DhikrLine ToLine(object o)
        {
            var d = Json.Dict(o);
            return new DhikrLine { Phrases = Json.List(d["phrases"]).Select(x => L.tr(Json.S(x))).ToList(), Times = Math.Max(1, Json.I(d["times"], 1)),
                Badge = string.IsNullOrEmpty(Json.S(d["badge"])) ? null : L.tr(Json.S(d["badge"])), Counts = Json.List(d["counts"]).Count == 0 ? null : Json.List(d["counts"]).Select(x => Json.I(x)).ToList() };
        }
        public static List<DhikrLine> PostCore { get { return Json.List(D("postPrayer")["core"]).Select(ToLine).ToList(); } }
        public static List<DhikrLine> PostExtras { get { return Json.List(D("postPrayer")["extras"]).Select(ToLine).ToList(); } }
        public static DhikrLine Tahlil10 { get { return ToLine(D("postPrayer")["tahlil10"]); } }
        public static DhikrLine FajrDua { get { return ToLine(D("postPrayer")["fajrDua"]); } }

        public static List<DhikrLine> PostPrayerLines(Prayer p)
        {
            var core = PostCore;
            if (p == Prayer.Fajr)
            {
                int day = (int)(DateTime.UtcNow.Date - new DateTime(2000, 1, 1)).TotalDays;
                core.Add(day % 2 == 0 ? Tahlil10 : FajrDua); return core;
            }
            if (p == Prayer.Maghrib) { core.Add(Tahlil10); return core; }
            var st = Kv.Open("state"); int i = st.Int("postPrayer.extra");
            st.Set("postPrayer.extra", i + 1);
            var ex = PostExtras; core.Add(ex[i % ex.Count]); return core;
        }
    }

    public class GuideTip { public string Title, Tip, Source; }

    /// <summary>One dhikr of the morning/evening set.</summary>
    public class DhikrItem { public int Id, Count; public string Text, Note; }

    public static class MorningEvening
    {
        public enum Kind { Morning, Evening }
        public static string Title(Kind k) { return k == Kind.Morning ? L.tr("أذكار الصباح") : L.tr("أذكار المساء"); }
        public static List<DhikrItem> List(Kind k)
        {
            var d = Json.Dict(Content.Root["morningEvening"]);
            return Json.List(d[k == Kind.Morning ? "morning" : "evening"]).Select(o =>
            {
                var x = Json.Dict(o);
                return new DhikrItem { Id = Json.I(x["id"]), Count = Json.I(x["count"], 1), Text = L.tr(Json.S(x["text"])), Note = string.IsNullOrEmpty(Json.S(x["note"])) ? null : L.tr(Json.S(x["note"])) };
            }).ToList();
        }
        public static readonly Dictionary<Kind, List<Msg>> Motivation = new Dictionary<Kind, List<Msg>> {
            { Kind.Morning, new List<Msg> {
                new Msg(L.tr("افتح يومك بذكر الله قبل ما تفتح الإيميل"), L.tr("خمس دقايق بتحرسك اليوم كله")),
                new Msg(L.tr("أذكار الصباح حصنك… البسه قبل ما تنزل الدنيا"), L.tr("قبل أي ميتنج، قبل أي تصميم")),
                new Msg(L.tr("من قال: بسم الله الذي لا يضر مع اسمه شيء… ثلاث مرات، لم تصبه فجأة بلاء"), L.tr("رواه أبو داود والترمذي")),
                new Msg(L.tr("وسبّحوه بكرةً وأصيلًا"), L.tr("الأحزاب ٤٢")),
                new Msg(L.tr("اليوم اللي بيبدأ بذكر الله… بيبقى أبرك"), L.tr("قولها وإنت بتشرب قهوتك")) } },
            { Kind.Evening, new List<Msg> {
                new Msg(L.tr("قبل ما الشمس تغيب… اقفل يومك في حفظ ربنا"), L.tr("أذكار المساء خمس دقايق")),
                new Msg(L.tr("اليوم خلص بكل ضغطه… سلّمه لربنا وارتاح"), L.tr("قول أذكار المساء دلوقتي")),
                new Msg(L.tr("من قال حين يمسي: أعوذ بكلمات الله التامات من شر ما خلق، لم تضره حُمة تلك الليلة"), L.tr("رواه الترمذي")),
                new Msg(L.tr("ألا بذكر الله تطمئن القلوب"), L.tr("الرعد ٢٨")),
                new Msg(L.tr("بات في حفظ الله… بكلمتين قبل الليل"), L.tr("أذكار المساء مستنياك")) } },
        };
        public static readonly Rotator Rot = new Rotator("recent.adhkarMotivation", 3);

        static string DayKey(Kind k) { return "adhkar." + k.ToString().ToLowerInvariant() + "." + Stores.DayKey(DateTime.Now); }
        public static bool IsDone(Kind k) { return Kv.Open("state").Bool(DayKey(k)); }
        public static void MarkDone(Kind k) { Kv.Open("state").Set(DayKey(k), true); }
        /// <summary>Which set is relevant now: morning from Fajr to Dhuhr, evening from Asr to Isha.</summary>
        public static Kind? Current(PrayerEngine e)
        {
            var now = e.Now; var t = e.Today;
            if (t.ContainsKey(Prayer.Fajr) && t.ContainsKey(Prayer.Dhuhr) && now >= t[Prayer.Fajr] && now < t[Prayer.Dhuhr]) return Kind.Morning;
            if (t.ContainsKey(Prayer.Asr) && t.ContainsKey(Prayer.Isha) && now >= t[Prayer.Asr] && now < t[Prayer.Isha]) return Kind.Evening;
            return null;
        }
    }

    /// <summary>Picks items at random while avoiding anything shown recently (persisted).</summary>
    public class Rotator
    {
        readonly string key; readonly int memory; static readonly Random rnd = new Random();
        public Rotator(string key, int memory) { this.key = key; this.memory = memory; }
        public Msg Pick(List<Msg> pool)
        {
            if (pool.Count == 0) return new Msg("");
            var st = Kv.Open("state"); var recent = st.StrList(key);
            int limit = Math.Min(memory, Math.Max(0, pool.Count - 1));
            var tail = recent.Skip(Math.Max(0, recent.Count - limit)).ToList();
            var fresh = pool.Where(m => !tail.Contains(m.Text)).ToList();
            var src = fresh.Count == 0 ? pool : fresh;
            var c = src[rnd.Next(src.Count)];
            recent.Add(c.Text); if (recent.Count > 60) recent.RemoveRange(0, recent.Count - 60);
            st.Set(key, recent.Cast<object>().ToList());
            return c;
        }
        public string PickStr(List<string> pool) { return Pick(pool.Select(s => new Msg(s)).ToList()).Text; }
    }

    public static class MessagePicker
    {
        public static readonly Rotator Adhan = new Rotator("recent.adhan", 20), DhikrR = new Rotator("recent.dhikr", 30),
            DuaR = new Rotator("recent.dua", 15), PalestineDuaR = new Rotator("recent.palestineDua", 10),
            UmmahR = new Rotator("recent.ummah", 5), PalestineR = new Rotator("recent.palestine", 8);
        static readonly Random rnd = new Random();

        public static void AdhanMessage(Prayer p, bool friday, out string headline, out Msg msg)
        {
            bool fri = friday && p == Prayer.Dhuhr;
            List<Msg> specific = fri ? Content.Friday : (Content.ByPrayer.ContainsKey(p) ? Content.ByPrayer[p] : new List<Msg>());
            var pool = specific.Concat(specific).Concat(Content.General).ToList();
            msg = Adhan.Pick(pool);
            var heads = fri ? Content.FridayHeadlines : (Content.Headlines.ContainsKey(p) ? Content.Headlines[p] : new List<string> { L.tr("حيّ على الصلاة") });
            headline = heads[rnd.Next(heads.Count)];
        }
    }

    // MARK: Fasting (sunnah days)

    public class FastingDay { public string Title, Detail, Source; }
    public class FastingStatus { public string Text; public int Dots, Filled; }

    public static class Fasting
    {
        static bool Prohibited(int m, int d) { return (m == 10 && d == 1) || (m == 12 && d >= 10 && d <= 13); }
        static string Days(int n) { return n == 1 ? L.tr("يوم") : n == 2 ? L.tr("يومين") : L.trf("%@ أيام", AR.Num(n)); }
        static void Hij(DateTime d, int adj, out int day, out int month) { int y; Hijri.Components(d, adj, out day, out month, out y); }

        /// <summary>Reasons to fast on a local date (empty on Eid / tashreeq).</summary>
        public static List<FastingDay> Reasons(DateTime day, int adj)
        {
            int d, m; Hij(day, adj, out d, out m);
            var o = new List<FastingDay>();
            if (Prohibited(m, d)) return o;
            if (m == 9) { o.Add(new FastingDay { Title = L.tr("رمضان"), Detail = L.tr("شهر الصيام… تقبّل الله منا ومنكم") }); return o; }
            if (m == 12 && d == 9) o.Add(new FastingDay { Title = L.tr("يوم عرفة"), Detail = L.tr("صيامه يكفّر السنة الماضية والباقية"), Source = L.tr("رواه مسلم") });
            else if (m == 12 && d < 9) o.Add(new FastingDay { Title = L.tr("العشر من ذي الحجة"), Detail = L.tr("ما من أيامٍ العملُ الصالح فيها أحبّ إلى الله من هذه الأيام"), Source = L.tr("رواه البخاري") });
            if (m == 1 && d == 9) o.Add(new FastingDay { Title = L.tr("تاسوعاء"), Detail = L.tr("لئن بقيتُ إلى قابلٍ لأصومنّ التاسع"), Source = L.tr("رواه مسلم") });
            if (m == 1 && d == 10) o.Add(new FastingDay { Title = L.tr("يوم عاشوراء"), Detail = L.tr("صيامه يكفّر السنة التي قبله"), Source = L.tr("رواه مسلم") });
            if (d >= 13 && d <= 15) o.Add(new FastingDay { Title = L.trf("الأيام البيض (%@ %@)", AR.Num(d), Hijri.MonthNames[m - 1]), Detail = L.tr("صيام ثلاثة أيام من كل شهر صيام الدهر كله"), Source = L.tr("متفق عليه") });
            if (m == 10 && d >= 2) o.Add(new FastingDay { Title = L.tr("ست من شوال"), Detail = L.tr("من صام رمضان ثم أتبعه ستًّا من شوال كان كصيام الدهر"), Source = L.tr("رواه مسلم") });
            if (day.DayOfWeek == DayOfWeek.Monday) o.Add(new FastingDay { Title = L.tr("يوم الاثنين"), Detail = L.tr("ذاك يومٌ وُلدتُ فيه، ويومٌ بُعثت فيه"), Source = L.tr("رواه مسلم") });
            else if (day.DayOfWeek == DayOfWeek.Thursday) o.Add(new FastingDay { Title = L.tr("يوم الخميس"), Detail = L.tr("تُعرض الأعمال يوم الاثنين والخميس، فأحبّ أن يُعرض عملي وأنا صائم"), Source = L.tr("رواه الترمذي") });
            if (o.Count == 0 && m == 1) o.Add(new FastingDay { Title = L.tr("شهر الله المحرّم"), Detail = L.tr("أفضل الصيام بعد رمضان شهر الله المحرّم"), Source = L.tr("رواه مسلم") });
            if (o.Count == 0 && m == 8) o.Add(new FastingDay { Title = L.tr("شعبان"), Detail = L.tr("كان النبي ﷺ يكثر الصيام في شعبان"), Source = L.tr("متفق عليه") });
            return o;
        }

        /// <summary>One line for today: "النهارده تاني يوم من الأيام البيض · فاضل بكرة".</summary>
        public static FastingStatus Status(DateTime day, int adj)
        {
            int d, m; Hij(day, adj, out d, out m);
            if (Prohibited(m, d)) return null;
            string month = Hijri.MonthNames[Math.Max(0, Math.Min(11, m - 1))];
            FastingStatus main = null;
            if (m == 9) main = new FastingStatus { Text = L.trf("رمضان · اليوم %@", AR.Num(d)) };
            else if (m == 12 && d >= 1 && d <= 8) main = new FastingStatus { Text = L.trf("العشر من ذي الحجة · اليوم %@ · فاضل %@ لعرفة", AR.Num(d), Days(9 - d)) };
            else if (m == 12 && d == 9) main = new FastingStatus { Text = L.tr("النهارده يوم عرفة") };
            else if (m == 1 && d == 8) main = new FastingStatus { Text = L.tr("بكرة تاسوعاء، وبعده عاشوراء إن شاء الله") };
            else if (m == 1 && d == 9) main = new FastingStatus { Text = L.tr("النهارده تاسوعاء · بكرة عاشوراء") };
            else if (m == 1 && d == 10) main = new FastingStatus { Text = L.tr("النهارده عاشوراء") };
            else if (m == 10 && d >= 2) main = new FastingStatus { Text = L.tr("أيام الست من شوال") };
            if (main == null && m != 9 && (m != 12 || d >= 14))
            {
                if (d == 12 && m != 12) main = new FastingStatus { Text = L.trf("الأيام البيض بتبدأ بكرة إن شاء الله (١٣–١٥ %@)", month), Dots = 3, Filled = 0 };
                else if (d == 13) main = new FastingStatus { Text = L.tr("النهارده أول يوم من الأيام البيض · فاضل يومين"), Dots = 3, Filled = 1 };
                else if (d == 14) main = new FastingStatus { Text = m == 12 ? L.tr("النهارده من الأيام البيض · فاضل بكرة") : L.tr("النهارده تاني يوم من الأيام البيض · فاضل بكرة"), Dots = 3, Filled = 2 };
                else if (d == 15) main = new FastingStatus { Text = L.tr("النهارده آخر يوم من الأيام البيض"), Dots = 3, Filled = 3 };
            }
            string weekly = day.DayOfWeek == DayOfWeek.Monday ? L.tr("يوم الاتنين") : day.DayOfWeek == DayOfWeek.Thursday ? L.tr("يوم الخميس") : null;
            if (main != null)
            {
                if (weekly != null && m != 9) main = new FastingStatus { Text = main.Text + " + " + weekly, Dots = main.Dots, Filled = main.Filled };
                return main;
            }
            if (weekly != null) return new FastingStatus { Text = L.trf("النهارده %@ — يوم صيام", weekly) };
            return null;
        }

        /// <summary>The evening reminder about tomorrow: "بكرة تاني يوم من الأيام البيض".</summary>
        public static string TomorrowPhrase(DateTime today, int adj)
        {
            var t = today.AddDays(1);
            int d, m; Hij(t, adj, out d, out m);
            if (Prohibited(m, d)) return null;
            var parts = new List<string>();
            if (m == 9) parts.Add(L.trf("بكرة اليوم %@ من رمضان", AR.Num(d)));
            else if (m == 12 && d >= 1 && d <= 8) parts.Add(L.trf("بكرة اليوم %@ من العشر من ذي الحجة", AR.Num(d)));
            else if (m == 12 && d == 9) parts.Add(L.tr("بكرة يوم عرفة"));
            else if (m == 1 && d == 9) parts.Add(L.tr("بكرة تاسوعاء"));
            else if (m == 1 && d == 10) parts.Add(L.tr("بكرة عاشوراء"));
            else if (m == 10 && d >= 2) parts.Add(L.tr("بكرة من أيام الست من شوال"));
            if (parts.Count == 0 && m != 9 && (m != 12 || d >= 14))
            {
                if (d == 13) parts.Add(L.tr("بكرة أول يوم من الأيام البيض"));
                else if (d == 14) parts.Add(m == 12 ? L.tr("بكرة من الأيام البيض") : L.tr("بكرة تاني يوم من الأيام البيض"));
                else if (d == 15) parts.Add(L.tr("بكرة آخر يوم من الأيام البيض"));
            }
            if (m != 9)
            {
                if (t.DayOfWeek == DayOfWeek.Monday) parts.Add(parts.Count == 0 ? L.tr("بكرة الاتنين") : L.tr("يوم الاتنين"));
                if (t.DayOfWeek == DayOfWeek.Thursday) parts.Add(parts.Count == 0 ? L.tr("بكرة الخميس") : L.tr("يوم الخميس"));
            }
            return parts.Count == 0 ? null : string.Join(" + ", parts);
        }
    }

    /// <summary>Voluntary prayers: Duha and Qiyam.</summary>
    public enum Nafl { Duha, Qiyam }
    public static class NaflInfo
    {
        public static string Title(this Nafl n) { return n == Nafl.Duha ? L.tr("صلاة الضحى") : L.tr("قيام الليل"); }
        public static string CommitText(this Nafl n) { return n == Nafl.Duha ? L.tr("هقوم أصلّي ركعتين دلوقتي") : L.tr("هقوم أصلّي دلوقتي"); }
        public static string CheckTitle(this Nafl n) { return n == Nafl.Duha ? L.tr("صلّيت الضحى؟") : L.tr("قمت الليل؟"); }

        public static DateTime? TimeOf(Nafl k, Dictionary<Prayer, DateTime> today, Dictionary<Prayer, DateTime> tomorrow)
        {
            if (k == Nafl.Duha)
            {
                if (!today.ContainsKey(Prayer.Sunrise) || !today.ContainsKey(Prayer.Dhuhr)) return null;
                var sr = today[Prayer.Sunrise]; return sr.AddSeconds((today[Prayer.Dhuhr] - sr).TotalSeconds * 0.45);
            }
            if (!today.ContainsKey(Prayer.Maghrib) || !tomorrow.ContainsKey(Prayer.Fajr)) return null;
            var m = today[Prayer.Maghrib]; return m.AddSeconds((tomorrow[Prayer.Fajr] - m).TotalSeconds * 2 / 3);
        }
        public static readonly Dictionary<Nafl, List<Msg>> Motivation = new Dictionary<Nafl, List<Msg>> {
            { Nafl.Duha, new List<Msg> {
                new Msg(L.tr("يُصبح على كل سُلامى من أحدكم صدقة… ويُجزئ من ذلك ركعتان يركعهما من الضحى"), L.tr("رواه مسلم")),
                new Msg(L.tr("صلاة الأوّابين حين ترمض الفصال"), L.tr("رواه مسلم")),
                new Msg(L.tr("ركعتين بس… والشغل هيستنّاك خمس دقايق"), L.tr("اقفل الشاشة، اتوضّى، وارجع أخفّ")),
                new Msg(L.tr("الضحى صدقة عن كل مفصل في جسمك… بركعتين"), L.tr("ابدأ يومك بيها")) } },
            { Nafl.Qiyam, new List<Msg> {
                new Msg(L.tr("ينزل ربنا كل ليلة إلى السماء الدنيا حين يبقى ثلث الليل الآخر، فيقول: من يدعوني فأستجيب له"), L.tr("متفق عليه")),
                new Msg(L.tr("أفضل الصلاة بعد الفريضة صلاة الليل"), L.tr("رواه مسلم")),
                new Msg(L.tr("تتجافى جنوبهم عن المضاجع يدعون ربهم خوفًا وطمعًا"), L.tr("السجدة ١٦")),
                new Msg(L.tr("الدعوة اللي شايلها في قلبك… دي ساعتها"), L.tr("ركعتين في ثلث الليل الأخير")),
                new Msg(L.tr("لو سهران على الشغل… خلّي آخر حاجة ركعتين وتر"), L.tr("واجعلوا آخر صلاتكم بالليل وترًا")) } },
        };
        public static readonly Rotator Rot = new Rotator("recent.nafl", 3);
        static string K(Nafl k, DateTime d) { return "nafl." + k.ToString().ToLowerInvariant() + "." + Stores.DayKey(d); }
        public static void Mark(Nafl k) { Kv.Open("state").Set(K(k, DateTime.Now), true); }
        public static bool Did(Nafl k, DateTime localDate) { return Kv.Open("state").Bool(K(k, localDate)); }
        public static int Count(Nafl k, int days) { int n = 0; for (int i = 0; i < days; i++) if (Did(k, DateTime.Now.AddDays(-i))) n++; return n; }
    }

    public static class SnoozeMotivation
    {
        public static readonly List<Msg> Lines = new List<Msg> {
            new Msg(L.tr("الشغل هيستنّاك… بس مين ضمن إنك هتلحق بعدين؟"), L.tr("ربنا بيناديك دلوقتي، والإجابة خمس دقايق.")),
            new Msg(L.tr("لو ده أهم إيميل في يومك… الصلاة أهم منه"), L.tr("ردّ على اللي خلقك الأول، وبعدين ردّ على أي حد.")),
            new Msg(L.tr("مفيش ديدلاين أقرب من الأذان"), L.tr("التصميم هيتسلّم، بس الوقت ده مش هيرجع.")),
            new Msg(L.tr("خمس دقايق مع ربنا… ويرجعلك يومك أبرك"), L.tr("البركة في الوقت بتبدأ من السجدة.")),
            new Msg(L.tr("التأجيل أول خطوة للتفويت"), L.tr("قوم دلوقتي وإنت لسه فاكر.")),
            new Msg(L.tr("إنت مش مستعجل على الشغل… إنت مستعجل على إيه؟"), L.tr("اللي فاضل في عمرك أهم من اللي فاضل في الفايل.")) };
        public static readonly List<Msg> Hadith = new List<Msg> {
            new Msg(L.tr("أحبُّ الأعمال إلى الله الصلاة على وقتها"), L.tr("متفق عليه")),
            new Msg(L.tr("أول ما يُحاسَب عليه العبد يوم القيامة الصلاة"), L.tr("رواه الترمذي والنسائي")),
            new Msg(L.tr("إنّ الصلاة كانت على المؤمنين كتابًا موقوتًا"), L.tr("النساء ١٠٣")),
            new Msg(L.tr("فويلٌ للمصلّين ۝ الذين هم عن صلاتهم ساهون"), L.tr("الماعون ٤-٥")) };
        public static readonly Rotator Rot = new Rotator("recent.snooze", 3), HadithRot = new Rotator("recent.snoozeHadith", 2);
    }
}
