using System;
using System.Collections.Generic;
using System.Linq;

namespace AZItqan
{
    /// <summary>«حديث اليوم» (Hadith.swift): one hadith a day, in order, from al-Bukhari / Muslim, with its explanation.
    /// Text comes verbatim from HadeethEnc.com (embedded hadith.json, exported from the Mac app).</summary>
    public class Hadith
    {
        public class Body { public string Title = "", Text = "", Source = "", Explanation = ""; public List<string> Hints = new List<string>(); }
        public string Id; public Body Ar = new Body(), En = new Body();
        public Body Current { get { return Lang.En ? En : Ar; } }

        static List<Hadith> all;
        public static List<Hadith> All
        {
            get
            {
                if (all != null) return all;
                all = new List<Hadith>();
                try
                {
                    foreach (var o in Json.List(Json.Parse(Res.Text("hadith.json"))))
                    {
                        var d = Json.Dict(o);
                        all.Add(new Hadith { Id = Json.S(d["id"]), Ar = ReadBody(d["ar"]), En = ReadBody(d["en"]) });
                    }
                }
                catch (Exception ex) { AppLog.Write("hadith: " + ex.Message); }
                return all;
            }
        }

        static Body ReadBody(object o)
        {
            var d = Json.Dict(o);
            return new Body
            {
                Title = Json.S(d["title"]), Text = Json.S(d["text"]), Source = Json.S(d["source"]), Explanation = Json.S(d["explanation"]),
                Hints = d.ContainsKey("hints") ? Json.List(d["hints"]).Select(x => Json.S(x)).ToList() : new List<string>()
            };
        }

        /// <summary>In order, one per calendar day, so none repeats until all have been shown.</summary>
        public static Hadith Of(DateTime date)
        {
            if (All.Count == 0) return null;
            int day = (int)(date.Date - DateTime.MinValue.Date).TotalDays + 1;   // the day number within the era, like the Mac
            return All[day % All.Count];
        }
    }
}
