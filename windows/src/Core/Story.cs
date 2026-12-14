using System;
using System.Collections.Generic;
using System.Linq;

namespace AZItqan
{
    /// <summary>One card to share (StoryCards.swift): a dhikr, a du'a, a verse, a verse with its tafsir, or a hadith.</summary>
    public class StoryItem
    {
        public enum Kind { Dhikr, Dua, Ayah, Tafsir, Hadith }
        public Kind K; public string Text = "", Source = "", Note, NoteSource, Notch = "";

        public string Title
        {
            get { switch (K) { case Kind.Dhikr: return L.tr("ذِكر"); case Kind.Dua: return L.tr("دعاء"); case Kind.Ayah: return L.tr("آية"); case Kind.Tafsir: return L.tr("آية وتفسير"); default: return L.tr("حديث"); } }
        }
        public string Symbol { get { switch (K) { case Kind.Dhikr: return "✦"; case Kind.Dua: return "🤲"; case Kind.Ayah: return "📖"; case Kind.Tafsir: return "📜"; default: return "❝"; } } }
        public uint Tint { get { switch (K) { case Kind.Dhikr: return AZ.LimeHex; case Kind.Dua: return 0x5968F3; case Kind.Ayah: return AZ.GoldHex; case Kind.Tafsir: return 0x6FE3C9; default: return 0x7CC4FF; } } }
        public bool IsQuran { get { return K == Kind.Ayah || K == Kind.Tafsir; } }
    }

    /// <summary>The verses (and their short tafsir) used by the cards: the Tanzil Uthmani text and التفسير الميسر, copied verbatim from the Mac app.</summary>
    public static class QuranCards
    {
        public class Ayah { public string Text, Ref, Tafsir; }
        static List<Ayah> all;
        public static List<Ayah> All
        {
            get
            {
                if (all != null) return all;
                all = new List<Ayah>();
                try
                {
                    foreach (var o in Json.List(Json.Parse(Res.Text("quran-cards.json"))))
                    {
                        var d = Json.Dict(o);
                        string t = d.ContainsKey("tafsir") && d["tafsir"] != null ? Json.S(d["tafsir"]) : null;
                        all.Add(new Ayah { Text = Json.S(d["text"]), Ref = Json.S(d["ref"]), Tafsir = string.IsNullOrEmpty(t) ? null : t });
                    }
                }
                catch (Exception ex) { AppLog.Write("quran cards: " + ex.Message); }
                return all;
            }
        }
    }

    public static class StoryPool
    {
        public static readonly Rotator Rot = new Rotator("recent.story", 25);

        static bool IsHadith(Msg m)
        {
            string s = m.Source; if (string.IsNullOrEmpty(s)) return false;
            if (s.Contains("رواه") || s.Contains("متفق")) return true;
            return new[] { "Sahih", "Sunan", "Jami'", "Musnad", "Agreed upon", "Bukhari", "Muslim", "Tirmidhi", "Nasa'i", "Abu Dawud", "Ibn Majah" }.Any(w => s.Contains(w));
        }
        /// <summary>A Quran reference ends with a number ("البقرة ٤٥" / "Al-Baqarah 45").</summary>
        static bool IsAyah(Msg m)
        {
            string s = m.Source; if (string.IsNullOrEmpty(s) || IsHadith(m) || s.Contains("—")) return false;
            return char.IsDigit(s[s.Length - 1]);
        }
        static IEnumerable<Msg> AllMotivation { get { return Content.General.Concat(Content.Friday).Concat(Content.ByPrayer.Values.SelectMany(x => x)); } }

        public static List<StoryItem> Items(StoryItem.Kind kind)
        {
            switch (kind)
            {
                case StoryItem.Kind.Dhikr: return Content.Reminders.Where(m => !IsAyah(m)).Concat(Content.Dhikr).Select(m => new StoryItem { K = kind, Text = m.Text, Source = m.Source ?? "" }).ToList();
                case StoryItem.Kind.Dua: return Content.Duas.Select(m => new StoryItem { K = kind, Text = m.Text, Source = m.Source ?? "" }).ToList();
                case StoryItem.Kind.Ayah: return QuranCards.All.Select(a => new StoryItem { K = kind, Text = a.Text, Source = a.Ref }).ToList();
                case StoryItem.Kind.Tafsir:
                    if (Lang.En) return new List<StoryItem>();   // the tafsir is Arabic
                    return QuranCards.All.Where(a => a.Tafsir != null).Select(a => new StoryItem { K = kind, Text = a.Text, Source = a.Ref, Note = a.Tafsir, NoteSource = L.tr("التفسير الميسّر") }).ToList();
                default: return AllMotivation.Where(IsHadith).Select(m => new StoryItem { K = kind, Text = "«" + m.Text + "»", Source = m.Source ?? "" }).ToList();
            }
        }

        public static List<StoryItem.Kind> Kinds
        {
            get
            {
                return Lang.En ? new List<StoryItem.Kind> { StoryItem.Kind.Dhikr, StoryItem.Kind.Dua, StoryItem.Kind.Ayah, StoryItem.Kind.Hadith }
                               : new List<StoryItem.Kind> { StoryItem.Kind.Dhikr, StoryItem.Kind.Dua, StoryItem.Kind.Ayah, StoryItem.Kind.Tafsir, StoryItem.Kind.Hadith };
            }
        }

        static readonly Random rng = new Random();

        /// <summary>Picks a card that fits the moment, never repeating recent ones. <paramref name="only"/> limits it to one type.</summary>
        public static StoryItem Pick(StoryItem.Kind? only, PrayerEngine engine)
        {
            StoryItem.Kind kind;
            if (only.HasValue) kind = only.Value;
            else
            {
                int hour = DateTime.Now.Hour; var bag = Kinds.ToList();
                if ((hour >= 4 && hour <= 11) || (hour >= 15 && hour <= 19)) bag.Add(StoryItem.Kind.Dhikr);   // morning / evening adhkar time
                if (engine != null && engine.IsFriday) { bag.Add(StoryItem.Kind.Ayah); bag.Add(StoryItem.Kind.Hadith); }
                if (!Lang.En) bag.Add(StoryItem.Kind.Tafsir);
                kind = bag[rng.Next(bag.Count)];
            }
            var pool = Items(kind); if (pool.Count == 0) pool = Items(StoryItem.Kind.Dhikr);
            var chosen = Rot.Pick(pool.Select(i => new Msg(i.Text, i.Source)).ToList());
            return Tidy(pool.FirstOrDefault(i => i.Text == chosen.Text && i.Source == (chosen.Source ?? "")) ?? pool[0]);
        }

        /// <summary>Breaks a long dhikr/du'a at its first comma so it sits nicely on two lines.</summary>
        public static StoryItem Tidy(StoryItem item)
        {
            if (item.IsQuran || item.Text.Length <= 24) return item;
            int i = item.Text.IndexOf("، ", StringComparison.Ordinal); if (i < 0) return item;
            return new StoryItem { K = item.K, Text = item.Text.Substring(0, i) + "،\n" + item.Text.Substring(i + 2), Source = item.Source, Note = item.Note, NoteSource = item.NoteSource, Notch = item.Notch };
        }

        /// <summary>One card for today (same all day): rotates through dhikr, du'a, verses and hadith by date.</summary>
        public static StoryItem Today()
        {
            int day = (int)(DateTime.Now.Date - DateTime.MinValue.Date).TotalDays + 1;
            var k = new[] { StoryItem.Kind.Dhikr, StoryItem.Kind.Ayah, StoryItem.Kind.Dua, StoryItem.Kind.Dhikr, StoryItem.Kind.Hadith }[day % 5];
            var pool = Items(k); if (pool.Count == 0) pool = Items(StoryItem.Kind.Dhikr);
            return Tidy(pool[(day / 5) % pool.Count]);
        }

        /// <summary>The dhikr / du'a that just showed in the island, as a card.</summary>
        public static StoryItem FromNotch(string text, string source, bool palestine)
        {
            bool dua = palestine || new[] { "اللهم", "ربّ", "ربنا", "ربِّ", "O Allah", "My Lord", "Our Lord" }.Any(p => text.StartsWith(p, StringComparison.Ordinal));
            return Tidy(new StoryItem { K = dua ? StoryItem.Kind.Dua : StoryItem.Kind.Dhikr, Text = text, Source = source ?? "" });
        }
    }

    /// <summary>What the small notch at the top of the card says.</summary>
    public enum StoryNotchLabel { Next, Hijri, Kind, None }

    public static class StoryNotch
    {
        public static string Title(StoryNotchLabel l)
        {
            switch (l) { case StoryNotchLabel.Next: return L.tr("الصلاة الجاية"); case StoryNotchLabel.Hijri: return L.tr("التاريخ الهجري"); case StoryNotchLabel.Kind: return L.tr("نوع الكارت"); default: return L.tr("فاضية"); }
        }
        public static StoryNotchLabel Saved
        {
            get { var s = Kv.Open("state").Str("story.notchLabel", "Next"); StoryNotchLabel v; return Enum.TryParse(s, out v) ? v : StoryNotchLabel.Next; }
            set { Kv.Open("state").Set("story.notchLabel", value.ToString()); }
        }
        public static string Text(StoryNotchLabel l, StoryItem item, PrayerEngine e)
        {
            switch (l)
            {
                case StoryNotchLabel.Next:
                    if (e == null) return "";
                    var n = e.Next; return L.trf("%@ بعد %@", n.Item1.Arabic(e.IsFriday && n.Item1 == Prayer.Dhuhr), AR.Countdown((n.Item2 - e.Now).TotalSeconds));
                case StoryNotchLabel.Hijri: return Hijri.Format(e != null ? e.LocalNow : DateTime.Now, e != null ? e.Adjust : 0);
                case StoryNotchLabel.Kind: return item.Title;
                default: return "";
            }
        }
    }
}
