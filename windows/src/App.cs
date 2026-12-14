using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace AZItqan
{
    /// <summary>Wires the engine, island, prayer screen, windows and tray together (the equivalent of AppDelegate.swift).</summary>
    public sealed class AppController : IDisposable
    {
        AppSettings s; PrayerEngine engine; IslandWindow island; DropWindow drop; LockController lockc; TrayIcon tray;
        StoryWindow storyW; SettingsWindow settingsW; JournalWindow journalW; GuideWindow guideW; RamadanWindow ramadanW;
        readonly IslandActions actions = new IslandActions();
        readonly Dictionary<Prayer, int> snoozesUsed = new Dictionary<Prayer, int>();
        Owed owed; DispatcherTimer owedTimer; int lastMinute = -1;
        DispatcherTimer meetingTimer;

        class Owed { public Prayer P; public DateTime Adhan, Ends, RelockAt, LastNudge = DateTime.UtcNow; public bool FinalDone, RelockDone; }

        public void Start(string[] args)
        {
            s = AppSettings.I;
            if (!s.LocationConfirmed && !s.CityAutoDone)
            {
                // first run: choose the city for them from the PC's time zone; they confirm it with one tap in Settings
                s.CityAutoDone = true;
                try { var guess = CityDetect.FromTimeZone(); if (guess != null) { s.CityId = guess.Id; s.MethodId = guess.Method; } } catch (Exception ex) { AppLog.Write("city auto: " + ex.Message); }
            }
            if (!s.Onboarded) { s.StartWithWindows = true; }
            Autostart.Apply(s.StartWithWindows);
            engine = new PrayerEngine(s);

            settingsW = new SettingsWindow(engine, TestLock, Restart);
            journalW = new JournalWindow(); guideW = new GuideWindow(); ramadanW = new RamadanWindow();
            storyW = new StoryWindow(engine);
            lockc = new LockController(); lockc.Ended += LockEnded;
            drop = new DropWindow();

            actions.OpenStory = it => storyW.ShowStory(it); actions.OpenSettings = () => settingsW.ShowIt(); actions.OpenJournal = () => journalW.ShowIt(); actions.OpenGuide = () => guideW.ShowIt();
            actions.OpenRamadan = () => ramadanW.ShowIt(); actions.OpenAdhkar = k => island.OpenReader(k);   // morning and evening both open inside the island actions.TestLock = TestLock;
            island = new IslandWindow(engine, actions); actions.Show = a => island.ShowAlert(a);
            island.Show();

            tray = new TrayIcon(engine) { Settings = actions.OpenSettings, Journal = actions.OpenJournal, Guide = actions.OpenGuide, Ramadan = actions.OpenRamadan, TestLock = TestLock, Adhkar = actions.OpenAdhkar, Exit = () => Application.Current.Shutdown() };
            Wire();
            engine.Ticked += OnTick;
            engine.Start();
            UpdateChecker.I.Start();
            if (args != null && args.Contains("--smoke")) Smoke();

            if (!s.LocationConfirmed || !s.TimeZoneMatches || !s.Onboarded)
            {
                s.Onboarded = true;
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; t.Tick += (a, b) => { t.Stop(); settingsW.ShowIt(); }; t.Start();
            }
        }

        // ------------------------------------------------------------------ --smoke: walk through the whole app once and log what happens
        void Smoke()
        {
            var steps = new List<KeyValuePair<string, Action>>();
            Action<string, Action> add = (n, a) => steps.Add(new KeyValuePair<string, Action>(n, a));
            add("settings pages", () => { settingsW.ShowTab(0, 0); });
            add("settings appearance", () => { settingsW.ShowTab(2, 0); });
            add("settings reminders", () => { settingsW.ShowTab(3, 2); });
            add("settings closed", () => settingsW.Hide());
            add("journal", () => journalW.ShowIt()); add("journal closed", () => journalW.Hide());
            add("guide", () => guideW.ShowIt()); add("guide closed", () => guideW.Hide());
            add("ramadan", () => ramadanW.ShowIt()); add("ramadan closed", () => ramadanW.Hide());
            for (int i = 0; i < 5; i++) { int tab = i; add("island tab " + tab, () => island.OpenAtTab(tab)); }
            add("story window", () => storyW.ShowStory(null)); add("story window card", () => storyW.ShowStory(StoryPool.Pick(StoryItem.Kind.Ayah, engine))); add("story window closed", () => storyW.Hide());
            add("island hadith", () => island.OpenHadith(true)); add("island hadith back", () => island.OpenHadith(false));
            add("island adhkar morning", () => island.OpenReader(MorningEvening.Kind.Morning)); add("island adhkar evening", () => island.OpenReader(MorningEvening.Kind.Evening));
            add("alert", () => island.ShowAlert(new Alert { Kind = "info", Icon = "🔔", Title = "smoke", Text = "alert", Seconds = 3 }.Add("ok", () => { }, true)));
            add("peek", () => island.ShowAlert(new Alert { Kind = "peek", Peek = true, Text = "smoke peek", Source = "test", Seconds = 3 }));
            add("owed strip", () => { owed = new Owed { P = Prayer.Dhuhr, Adhan = DateTime.UtcNow, Ends = DateTime.UtcNow.AddHours(2), RelockAt = DateTime.UtcNow.AddHours(1) }; UpdateOwedUI(); });
            add("owed alert", () => island.ShowAlert(OwedAlert()));
            add("owed cleared", () => { owed = null; UpdateOwedUI(); });
            add("test lock (real)", () => TestLock());
            add("lock proof", () => lockc.OpenProofDirect());
            add("lock finish (prayed) -> adhkar drop", () => lockc.Finish(LockEnd.Prayed));
            add("drop running", () => { });
            add("friday last hour alert", () => island.ShowAlert(new Alert { Kind = "info", Icon = "✨", Title = "smoke", Text = "last hour", Seconds = 3 }));
            int n = 0;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            timer.Tick += (a, b) =>
            {
                if (n >= steps.Count) { timer.Stop(); AppLog.Write("SMOKE DONE: " + steps.Count + " steps"); Application.Current.Shutdown(); return; }
                var s = steps[n++];
                try { AppLog.Write("smoke " + n + "/" + steps.Count + ": " + s.Key); s.Value(); }
                catch (Exception ex) { AppLog.Write("SMOKE FAILED at " + s.Key + ": " + ex); }
            };
            timer.Start();
        }
        public void Dispose() { try { if (tray != null) tray.Dispose(); AdhanPlayer.Stop(); } catch { } }

        void Restart(string why)
        {
            try
            {
                string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 2 127.0.0.1 >nul & start \"\" \"" + exe + "\"") { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
            }
            catch { }
            Application.Current.Shutdown();
        }

        void OnTick()
        {
            island.OnEngineTick();
            int m = DateTime.Now.Minute + DateTime.Now.Hour * 60;
            if (m != lastMinute) { lastMinute = m; tray.Update(); DailyChecks(); }
        }

        // ------------------------------------------------------------------ alerts helpers
        void Info(string title, string text, double secs = 6) { island.ShowAlert(new Alert { Kind = "info", Icon = "✦", Title = title, Text = text, Seconds = secs }); }
        string Name(Prayer p) { return p.Arabic(engine.IsFriday && p == Prayer.Dhuhr); }

        void WhenUnlocked(Action f, int tries = 0)
        {
            if (!lockc.IsShowing) { f(); return; }
            if (tries > 240) return;
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) }; t.Tick += (a, b) => { t.Stop(); WhenUnlocked(f, tries + 1); }; t.Start();
        }

        void Wire()
        {
            engine.OnAdhan += Adhan;
            engine.OnPreAlert += (p, t) =>
            {
                bool jamaah = p != Prayer.Fajr && new Random().Next(2) == 0;
                var a = new Alert { Kind = "pre", Icon = "🔔", Title = L.trf("قرّب ميعاد %@", Name(p)), Seconds = 14,
                    TextFn = () => jamaah ? L.tr("صلاة الجماعة أفضل من صلاة الفرد بسبع وعشرين درجة — متفق عليه") : L.trf("الأذان بعد %@ — احفظ شغلك", AR.Countdown((t - engine.Now).TotalSeconds)) };
                if (Buddy.Enabled && Buddy.Phone.Length > 0) a.Add(L.tr("ابعت لصاحبك"), () => W.Open(Buddy.WebUrl(Buddy.Message(p, engine.IsFriday && p == Prayer.Dhuhr))), true, false, false);
                island.ShowAlert(a);
                System.Media.SystemSounds.Asterisk.Play();
            };
            engine.OnReminder += (m, pal) =>
            {
                if (owed != null || lockc.IsShowing) return;
                island.ShowAlert(new Alert { Kind = "peek", Peek = true, Text = m.Text, Source = m.Source, Tint = pal ? AZ.Green : AZ.Lime, Seconds = Math.Max(4, s.PeekSeconds), Sticky = false });
            };
            engine.OnFasting += reasons =>
            {
                var r = reasons.FirstOrDefault();
                string detail = r == null ? "" : (r.Source != null ? "«" + r.Detail + "» — " + r.Source : r.Detail);
                string phrase = Fasting.TomorrowPhrase(engine.LocalNow, s.HijriAdjust) ?? L.trf("بكرة إن شاء الله %@", string.Join(" · ", reasons.Select(x => x.Title)));
                island.ShowAlert(new Alert { Kind = "fasting", Icon = "🌙", Tint = AZ.Gold, Title = L.tr("تذكير بالصيام"), Text = phrase + L.tr(" — نوِيت؟"), Source = detail, Seconds = 12 });
            };
            engine.OnSleep += (fajr, hours) =>
            {
                if (lockc.IsShowing) return;
                string t = AR.Time(fajr, engine.Tz, true);
                string text = hours >= 6 ? L.trf("الفجر الساعة %@… لو نمت دلوقتي هتاخد %@ ساعات نوم إن شاء الله", t, AR.Num(hours)) : L.trf("الفجر الساعة %@… نام دلوقتي عشان تلحقه إن شاء الله", t);
                island.ShowAlert(new Alert { Kind = "sleep", Icon = "😴", Tint = AZ.Blue, Title = L.tr("نوم الفجر"), Text = text, Seconds = 14 });
            };
            engine.OnHifz += () => WhenUnlocked(() =>
                island.ShowAlert(new Alert { Kind = "hifz", Icon = "📖", Title = L.tr("وردك من الحفظ"), Text = L.trf("وردك النهارده %@ سطر… حفظته؟ «وفي ذلك فليتنافس المتنافسون»", AR.Num(Hifz.LinesPerDay)), Seconds = 30 }
                    .Add(L.tr("حفظته ✓"), () => { Hifz.LogToday(); Info(L.tr("ما شاء الله… تقبّل الله"), L.tr("اتسجلت في تقريرك")); }, true).Add(L.tr("لسه"), null, false, true)));
            engine.OnUmrah += () => WhenUnlocked(() =>
                island.ShowAlert(new Alert { Kind = "umrah", Icon = "🕋", Title = L.tr("حصّالة العمرة"), Text = L.trf("فاضلك %@ للعمرة… حطّيت حاجة في الحصّالة الأسبوع ده؟", AR.Money(Math.Max(0, Umrah.Cost - Umrah.Saved))), Seconds = 30 }
                    .Add(L.tr("افتح الحصّالة"), () => island.OpenAtTab(3), true).Add(L.tr("بعدين"), null, false, true)));
            engine.OnLastHour += () => WhenUnlocked(() =>
                island.ShowAlert(new Alert { Kind = "info", Icon = "✨", Tint = AZ.Gold, Title = L.tr("ساعة الإجابة قبل المغرب"), Text = L.tr("ادعي دلوقتي لنفسك ولأهلك… «فالتمسوها آخر ساعة بعد العصر»"), Seconds = 60 }));
            engine.OnAdhkar += k => WhenUnlocked(() =>
            {
                if (MorningEvening.IsDone(k)) return;
                var m = MorningEvening.Rot.Pick(MorningEvening.Motivation[k]);
                island.ShowAlert(new Alert { Kind = "adhkar", Icon = k == MorningEvening.Kind.Morning ? "🌅" : "🌇", Tint = k == MorningEvening.Kind.Morning ? AZ.Gold : AZ.B(0x9BA6FF), Title = MorningEvening.Title(k), Text = m.Text, Source = m.Source, Seconds = 40 }
                    .Add(L.tr("افتح الأذكار"), () => island.OpenReader(k), true).Add(L.tr("بعدين"), null, false, true));
            });
            engine.OnWird += () => WhenUnlocked(() =>
            {
                var m = QuranWird.Rot.Pick(QuranWird.Motivation); int pages = s.WirdPages;
                island.ShowAlert(new Alert { Kind = "wird", Icon = "📖", Title = L.tr("وردك اليومي من القرآن"), Text = L.trf("%@ صفحات · من صفحة %@ لـ %@", AR.Num(pages), AR.Num(QuranWird.Page), AR.Num(QuranWird.RangeTo(pages))), Source = m.Line, Seconds = 30 }
                    .Add(L.tr("افتح المصحف"), () => W.Open(QuranWird.MushafUrl), true, false, true)
                    .Add(L.tr("اقرأها"), () => { QuranWird.MarkRead(pages); Info(L.tr("ما شاء الله… تقبّل الله"), L.tr("اتسجلت في تقريرك")); }).Add(L.tr("بعدين"), null, false, true));
            });
            engine.OnNafl += k => WhenUnlocked(() =>
            {
                var m = NaflInfo.Rot.Pick(NaflInfo.Motivation[k]);
                island.ShowAlert(new Alert { Kind = "nafl", Icon = k == Nafl.Duha ? "☀" : "🌙", Tint = k == Nafl.Duha ? AZ.Gold : AZ.B(0x9BA6FF), Title = k == Nafl.Duha ? L.tr("وقت صلاة الضحى") : L.tr("الثلث الأخير من الليل… قيام الليل"), Text = m.Text, Source = m.Source, Seconds = 25 }
                    .Add(k.CommitText(), () => { Info(L.tr("ربنا يعينك"), L.tr("بكرة إن شاء الله… ولو ركعتين")); AskNaflLater(k); }, true).Add(L.tr("مش النهارده"), null, false, true));
            });
            engine.OnSadaqa += () => WhenUnlocked(() =>
            {
                if (SadaqaLog.Gave()) return; var m = SadaqaLog.Rot.Pick(SadaqaLog.Motivation);
                island.ShowAlert(new Alert { Kind = "sadaqa", Icon = "🤲", Tint = AZ.Gold, Title = L.tr("صدقة النهارده"), Text = m.Text, Source = m.Source, Seconds = 40 }
                    .Add(L.tr("طلّعت ✓"), () => { SadaqaLog.MarkGiven(); Info(L.tr("ما شاء الله… تقبّل الله"), L.tr("اتسجلت في تقريرك")); }, true)
                    .Add(L.tr("صدقة من غير فلوس"), () => { var f = SadaqaLog.FreeRot.Pick(SadaqaLog.FreeIdeas); island.ShowAlert(new Alert { Icon = "🤲", Tint = AZ.Gold, Title = L.tr("صدقة من غير فلوس"), Text = f.Text, Source = f.Source, Seconds = 9 }); }, false, false, true)
                    .Add(L.tr("بعدين"), null, false, true));
            });
            engine.OnRahim += (id, msg) => WhenUnlocked(() =>
            {
                var person = id == null ? null : Rahim.People.FirstOrDefault(x => x.Id == id);
                string idea = Rahim.IdeaRot.PickStr(Content.RahimIdeas);
                var a = new Alert { Kind = "rahim", Icon = "🤝", Tint = AZ.Blue, Title = L.tr("صلة الرحم"), Source = msg.Line, Seconds = 30 };
                if (person != null)
                {
                    int? d = Rahim.DaysSince(person);
                    a.Text = d.HasValue && d.Value >= 2 ? L.trf("بقالك %@ يوم مكلّمتش %@… %@", AR.Num(d.Value), person.Name, idea) : L.trf("النهارده دور %@… %@", person.Name, idea);
                    a.Add(L.tr("كلّمته"), () => { Rahim.MarkContacted(person.Id); Info(L.tr("ما شاء الله… تقبّل الله"), L.tr("اتسجلت في تقريرك")); }, true)
                     .Add(L.tr("فكّرني الليلة"), () => Rahim.Snooze(person.Id), false, true).Add(L.tr("مش النهارده"), () => Rahim.SkipToday(person.Id), false, true);
                }
                else { a.Text = msg.Text; a.Source = null; a.Add(L.tr("ضيف حد"), () => island.OpenAtTab(2), true).Add(L.tr("بعدين"), null, false, true); }
                island.ShowAlert(a);
            });
            UpdateChecker.I.Available += r => WhenUnlocked(() =>
                island.ShowAlert(new Alert { Kind = "update", Icon = "⬇", Title = L.trf("فيه تحديث جديد لـ AZ Itqan · %@", r.Version), Text = r.Notes, Seconds = 30 }
                    .Add(L.tr("حمّل التحديث"), () => { Info(L.tr("بنحمّل التحديث…"), L.tr("هيتفتح البرنامج تاني لوحده"), 8); UpdateChecker.I.DownloadAndInstall(null, () => Info(L.tr("مقدرناش نحمّل التحديث"), L.tr("جرّب تاني بعد شوية"))); }, true).Add(L.tr("بعدين"), null, false, true)));
        }

        void AskNaflLater(Nafl k)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMinutes(12) };
            t.Tick += (a, b) =>
            {
                t.Stop();
                WhenUnlocked(() => island.ShowAlert(new Alert { Kind = "naflCheck", Icon = "✓", Title = k.CheckTitle(), Text = k == Nafl.Duha ? L.tr("لو صلّيتها، سجّلها عشان تبان في تقريرك") : L.tr("لو قمت، سجّلها عشان تبان في تقريرك"), Seconds = 20 }
                    .Add(L.tr("الحمد لله ✓"), () => { NaflInfo.Mark(k); Info(L.tr("ما شاء الله… تقبّل الله"), L.tr("اتسجلت في تقريرك")); }, true).Add(L.tr("لسه"), null, false, true)));
            };
            t.Start();
        }

        // ------------------------------------------------------------------ daily checks (zakat / Ramadan)
        void DailyChecks()
        {
            if (lockc.IsShowing) return;
            var local = engine.LocalNow; var st = Kv.Open("state");
            string day = Stores.DayKey(local);
            // Zakat: a week before and on the day (once each)
            if (local.Hour >= 11)
            {
                var n = Zakat.DaysUntilDue(s.HijriAdjust);
                if (n.HasValue && (n.Value == 7 || n.Value == 0) && !st.Bool("zakatNotice." + day))
                {
                    st.Set("zakatNotice." + day, true);
                    string amount = Zakat.ReachesNisab ? L.trf("زكاتك تقريبًا %@ %@", AR.Money(Zakat.Amount), Zakat.Currency) : L.tr("احسبها من قسم «العطاء» في النوتش");
                    island.ShowAlert(new Alert { Kind = "zakat", Icon = "⚖", Tint = AZ.Gold, Title = n.Value == 0 ? L.tr("ميعاد زكاتك النهارده") : L.tr("زكاتك بعد أسبوع إن شاء الله"), Text = L.trf("«وأقيموا الصلاة وآتوا الزكاة» · %@", amount), Seconds = 40 }
                        .Add(L.tr("احسبها"), () => island.OpenAtTab(1), true).Add(L.tr("بعدين"), null, false, true));
                }
            }
            // Ramadan plan reminders
            if (local.Hour >= 10 && !st.Bool("ramadanNotice." + day))
            {
                Alert a = null; int adj = s.HijriAdjust; var goals = RamadanPlan.Goals();
                var rd = RamadanPlan.DayOfRamadan(local, adj);
                if (rd.HasValue)
                {
                    var pending = RamadanPlan.Pending(); string goal = pending.Count > 0 ? pending[new Random().Next(pending.Count)].Text : null;
                    if (rd.Value == 1) { string list = string.Join(" · ", goals.Take(2).Select(g => g.Text)); a = Ram(L.tr("رمضان كريم… أهلاً رمضان"), list.Length == 0 ? L.tr("اكتب خطتك دلوقتي وابدأ من النهارده") : L.trf("دي خطتك اللي كتبتها: %@", list)); }
                    else if (rd.Value == 21) a = Ram(L.tr("العشر الأواخر بدأت"), L.tr("قيام وليلة القدر… راجع خطتك وكمّل اللي فاضل"));
                    else a = Ram(L.trf("رمضان · اليوم %@", AR.Num(rd.Value)), goal != null ? L.trf("خطتك النهارده: %@", goal) : L.tr("خلّصت خطتك؟ ما شاء الله… زوّد هدف جديد"));
                }
                else
                {
                    int days = RamadanPlan.DaysUntil(local, adj);
                    if (new[] { 30, 20, 15, 10, 7, 5, 3, 2, 1 }.Contains(days)) a = Ram(L.trf("رمضان بعد %@ يوم إن شاء الله", AR.Num(days)), goals.Count == 0 ? L.tr("جهّزت خطتك؟ اكتبها من دلوقتي") : L.trf("عندك %@ أهداف مكتوبة… جاهز؟", AR.Num(goals.Count)));
                }
                if (a != null) { st.Set("ramadanNotice." + day, true); island.ShowAlert(a); }
            }
        }
        Alert Ram(string title, string text) { return new Alert { Kind = "ramadan", Icon = "🌙", Tint = AZ.Gold, Title = title, Text = text, Seconds = 25 }.Add(L.tr("خطتي لرمضان"), () => ramadanW.ShowIt(), true).Add(L.tr("بعدين"), null, false, true); }

        // ------------------------------------------------------------------ the prayer screen
        void Adhan(Prayer p, DateTime t)
        {
            if (!s.Locks(p))
            {
                AdhanPlayer.Play(s);
                island.ShowAlert(new Alert { Kind = "adhan", Icon = "🕌", Title = L.trf("حان وقت %@", Name(p)), Text = L.tr("قوم صلّي… وبعدين كمّل شغلك"), Seconds = 25 }
                    .Add(L.tr("صلّيت"), () => { PrayerLog.Mark(p, t, engine.Tz, false); PostPrayer(p); }, true).Add(L.tr("بعدين"), null, false, true));
                return;
            }
            if (!s.LocationConfirmed || !s.TimeZoneMatches)
            {
                AdhanPlayer.Play(s);
                island.ShowAlert(new Alert { Kind = "adhan", Icon = "🕌", Title = L.trf("حان وقت %@", Name(p)), Text = L.tr("أكّد مدينتك الأول من الإعدادات عشان شاشة الصلاة تشتغل في وقتها"), Seconds = 25 }
                    .Add(L.tr("الإعدادات"), () => settingsW.ShowIt(), true));
                return;
            }
            if (s.DeferInMeetings && Native.InMeeting())
            {
                island.ShowAlert(new Alert { Kind = "deferred", Icon = "🕌", Title = L.trf("حان وقت %@", Name(p)), Text = L.tr("شكلك في ميتنج… هنقفل الشاشة أول ما تخلص"), Seconds = 12 });
                var end = engine.PrayerEnds(p, t); if (meetingTimer != null) meetingTimer.Stop();
                meetingTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
                meetingTimer.Tick += (a, b) =>
                {
                    if (DateTime.UtcNow >= end.AddMinutes(-15)) { meetingTimer.Stop(); ShowLock(p, t, null, false); return; }
                    if (!Native.InMeeting()) { meetingTimer.Stop(); ShowLock(p, t, null, false); }
                };
                meetingTimer.Start(); return;
            }
            ShowLock(p, t, null, false);
        }

        void ShowLock(Prayer p, DateTime t, string note, bool test, double? doneAfter = null, bool sound = true, bool allowEmergency = true)
        {
            var now = DateTime.UtcNow;
            if (!test && !(s.TimeZoneMatches && s.LocationConfirmed && now >= t.AddSeconds(-60) && now < engine.PrayerEnds(p, t))) return;
            if (lockc.IsShowing) return;
            island.DismissAlert(); island.SuppressForLock(true);
            if (sound && !test) AdhanPlayer.Play(s);
            int used; snoozesUsed.TryGetValue(p, out used);
            lockc.Show(p, t, s, Math.Max(0, s.MaxSnoozes - used), engine.IsFriday && p == Prayer.Dhuhr, note, test, engine.Tz, doneAfter, allowEmergency);
        }

        void TestLock()
        {
            if (lockc.IsShowing) return;
            var n = engine.Next; ShowLock(n.Item1, DateTime.UtcNow, null, true, 5);   // like the Mac: the test unlocks after 5 seconds
        }

        void LockEnded(LockEnd reason)
        {
            AdhanPlayer.Stop(); island.SuppressForLock(false);
            var p = lockc.Model.Prayer; var t = lockc.Model.AdhanTime; bool test = lockc.Model.IsTest;
            if (test)
            {
                if (reason == LockEnd.Prayed) { drop.Play(Content.PostPrayerLines(p), () => Info(L.tr("خلصت التجربة"), L.tr("شاشة الصلاة هتظهر بجد في وقت الأذان بإذن الله"), 5)); }
                else Info(L.tr("خلصت التجربة"), L.tr("شاشة الصلاة هتظهر بجد في وقت الأذان بإذن الله"), 5);
                return;
            }
            switch (reason)
            {
                case LockEnd.Snoozed:
                    { int u; snoozesUsed.TryGetValue(p, out u); snoozesUsed[p] = u + 1; int mins = s.SnoozeMinutes;
                      Info(L.trf("اتأجّلت %@ دقايق", AR.Num(mins)), L.trf("هنفكّرك بصلاة %@ تاني", Name(p)), 6);
                      var tm = new DispatcherTimer { Interval = TimeSpan.FromMinutes(mins) };
                      tm.Tick += (a, b) => { tm.Stop(); if (!lockc.IsShowing) ShowLock(p, t, null, false); }; tm.Start(); break; }
                case LockEnd.Prayed:
                    if (owed != null && owed.P == p) { owed = null; UpdateOwedUI(); }
                    PostPrayer(p); break;
                case LockEnd.Emergency:
                    StartOwed(p, t); Owe(); break;
            }
        }

        /// <summary>After «صلّيت»: adhkar drop out of the island, then the journal prompt / accepted card.</summary>
        void PostPrayer(Prayer p)
        {
            engine.Recompute();
            drop.Play(Content.PostPrayerLines(p), () =>
            {
                if ((p == Prayer.Fajr || p == Prayer.Isha) && !Journal.WroteToday)
                    island.ShowAlert(new Alert { Kind = "journal", Icon = "📓", Tint = AZ.Gold, Title = L.tr("يومياتي"), Text = Journal.Prompt(p), Seconds = 14 }.Add(L.tr("اكتبها"), () => journalW.ShowIt(), true).Add(L.tr("بعدين"), null, false, true));
                else Info(L.tr("تقبّل الله منك"), L.tr("اللهم اجعلنا من المقيمين الصلاة"));
            });
        }

        // ------------------------------------------------------------------ owed (emergency follow-up)
        void StartOwed(Prayer p, DateTime t)
        {
            owed = new Owed { P = p, Adhan = t, Ends = engine.PrayerEnds(p, t), RelockAt = DateTime.UtcNow.AddMinutes(s.FollowUpMinutes) };
            if (owedTimer == null) { owedTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) }; owedTimer.Tick += (a, b) => CheckOwed(); }
            owedTimer.Start(); UpdateOwedUI();
        }
        void Owe() { if (owed != null) island.ShowAlert(OwedAlert()); }
        Alert OwedAlert()
        {
            var o = owed;
            return new Alert { Kind = "owed", Icon = "⏳", Tint = AZ.Coral, Title = L.trf("لسه ما صلّيتش %@", o.P.Arabic(engine.IsFriday && o.P == Prayer.Dhuhr)), Text = L.tr("قوم صلّي… ولا صلّيت خلاص؟"), Seconds = 12 }
                .Add(L.tr("صلّيت ✓"), ConfirmOwed, true).Add(L.tr("يلا أصلّي"), LockOwedNow);
        }
        void UpdateOwedUI()
        {
            if (owed == null) { island.OwedText = null; if (owedTimer != null) owedTimer.Stop(); island.RefreshIdle(); return; }
            island.OwedText = L.trf("لسه ما صلّيتش %@… قوم صلّي", owed.P.Arabic(engine.IsFriday && owed.P == Prayer.Dhuhr));
            island.RefreshIdle();
        }
        void CheckOwed()
        {
            if (owed == null) { owedTimer.Stop(); return; }
            var o = owed; var now = DateTime.UtcNow;
            if (now >= o.Ends) { owed = null; UpdateOwedUI(); return; }
            if (lockc.IsShowing) return;
            var lastCall = o.Ends.AddMinutes(-15);
            if (!o.FinalDone && now >= lastCall) { o.FinalDone = true; o.RelockDone = true; ShowLock(o.P, o.Adhan, L.trf("وقت %@ قرّب يخلص", Name(o.P)), false, null, true, false); }
            else if ((now - o.LastNudge).TotalMinutes >= 10 && island.AlertIsEmpty && !island.IsBusy) { o.LastNudge = now; island.ShowAlert(OwedAlert()); }
            else if (!o.RelockDone && now >= o.RelockAt) { o.RelockDone = true; ShowLock(o.P, o.Adhan, L.trf("لسه ما صلّيتش %@", Name(o.P)), false, null, true, false); }
        }
        void LockOwedNow() { if (owed == null || lockc.IsShowing) return; owed.RelockDone = true; ShowLock(owed.P, owed.Adhan, L.tr("يلا بينا… ربنا مستنيك"), false, null, false, false); }
        void ConfirmOwed()
        {
            if (owed == null || lockc.IsShowing) return;
            ShowLock(owed.P, owed.Adhan, L.tr("الحمد لله"), false, 0, false, false); lockc.OpenProofDirect();
        }
    }
}
