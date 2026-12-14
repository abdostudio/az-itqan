using System;
using System.Collections.Generic;
using System.Linq;

namespace AZItqan
{
    /// <summary>Friday's own card (Friday.swift): al-Kahf, salawat, the sunan of the day and the last hour before Maghrib.
    /// What is ticked belongs to that Friday only; the next one starts clean. Thursday evening counts for the coming Friday.</summary>
    public static class FridayStore
    {
        static readonly Kv kv = Kv.Open("state");
        public static bool Preview;   // the snapshot mode shows the card on any day

        public static List<KeyValuePair<string, string>> Sunan
        {
            get
            {
                return new List<KeyValuePair<string, string>> {
                    new KeyValuePair<string, string>("ghusl", L.tr("الغُسل")), new KeyValuePair<string, string>("siwak", L.tr("السواك")),
                    new KeyValuePair<string, string>("scent", L.tr("الطيب")), new KeyValuePair<string, string>("clothes", L.tr("أحسن لبس")),
                    new KeyValuePair<string, string>("early", L.tr("التبكير")) };
            }
        }

        static string day = ""; static bool kahf; static int salawat; static HashSet<string> done = new HashSet<string>();

        public static bool RemindLastHour { get { return kv.Bool("friday.lastHour", true); } set { kv.Set("friday.lastHour", value); } }
        public static bool Kahf { get { Load(); return kahf; } }
        public static int Salawat { get { Load(); return salawat; } }
        public static bool Done(string id) { Load(); return done.Contains(id); }

        /// <summary>Reads the current day's ticks (cheap; called whenever the card is shown or touched).</summary>
        public static void Load()
        {
            bool thursday = DateTime.Now.DayOfWeek == DayOfWeek.Thursday;
            string today = Stores.DayKey(thursday ? DateTime.Now.AddDays(1) : DateTime.Now);
            if (today == day) return;
            day = today;
            bool fresh = kv.Str("friday.day") == today;
            kahf = fresh && kv.Bool("friday.kahf");
            salawat = fresh ? kv.Int("friday.salawat") : 0;
            var list = fresh ? kv.Str("friday.sunan") : "";
            done = new HashSet<string>(list.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
        }

        static void Save()
        {
            kv.SetQuiet("friday.day", day); kv.SetQuiet("friday.kahf", kahf); kv.SetQuiet("friday.salawat", salawat);
            kv.Set("friday.sunan", string.Join(",", done));
        }

        public static void ToggleKahf() { Load(); kahf = !kahf; Save(); }
        public static void AddSalawat() { Load(); salawat++; Save(); }
        public static void ClearSalawat() { Load(); salawat = 0; Save(); }
        public static void Toggle(string id) { Load(); if (!done.Remove(id)) done.Add(id); Save(); }

        public static bool Shows(bool window) { return window || Preview; }
    }
}
