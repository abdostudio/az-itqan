using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AZItqan;

namespace AZItqan
{
    public static class L { public static string tr(string s) { return s; } public static string trf(string s, params object[] a) { return s; } }
    public static class AR { public static string Num(int n) { return n.ToString(); } }
}

class P
{
    static void Main(string[] args)
    {
        string id = args.Length > 0 ? args[0] : "cairo";
        string date = args.Length > 1 ? args[1] : "2026-11-30";
        var cities = File.ReadAllText("../../shared/cities.json");
        var c = System.Text.Json.JsonDocument.Parse(cities).RootElement.EnumerateArray().First(e => e.GetProperty("id").GetString() == id);
        var calc = new PrayerCalculator {
            Loc = new Location { Name = id, Latitude = c.GetProperty("lat").GetDouble(), Longitude = c.GetProperty("lng").GetDouble(), TimeZoneId = c.GetProperty("tz").GetString() },
            Method = CalcMethod.ById(c.GetProperty("method").GetString()), AsrFactor = 1, HighLatRule = HighLat.AngleBased };
        var d = DateTime.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var t = calc.TimesForDay(d.Year, d.Month, d.Day);
        var tz = calc.Loc.TimeZone;
        int hd, hm, hy; Hijri.Components(d, 0, out hd, out hm, out hy);
        Console.WriteLine($"{id} [{calc.Method.Id}] hijri {hd}/{hm}/{hy}");
        foreach (var p in Prayers.All) Console.WriteLine($"  {p.Key()}: {TimeZoneInfo.ConvertTimeFromUtc(t[p], tz):HH:mm}");
    }
}
