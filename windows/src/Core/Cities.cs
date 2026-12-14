using System;
using System.Collections.Generic;
using System.Linq;

namespace AZItqan
{
    public class City
    {
        public string Id, Name, NameEn, Country, CountryEn, Tz, Method; public double Lat, Lng;
        public string Display { get { return Lang.En ? NameEn : Name; } }
        public string CountryDisplay { get { return Lang.En ? CountryEn : Country; } }
        public Location Location { get { return new Location { Name = Display, Latitude = Lat, Longitude = Lng, TimeZoneId = Tz }; } }
    }

    public static class Cities
    {
        static List<City> all;
        public static List<City> All
        {
            get
            {
                if (all != null) return all;
                all = new List<City>();
                foreach (var o in Json.List(Json.Parse(Res.Text("cities.json"))))
                {
                    var d = Json.Dict(o);
                    all.Add(new City { Id = Json.S(d["id"]), Name = Json.S(d["name"]), NameEn = Json.S(d["nameEn"]), Country = Json.S(d["country"]),
                        CountryEn = Json.S(d["countryEn"]), Tz = Json.S(d["tz"]), Method = Json.S(d["method"]),
                        Lat = Convert.ToDouble(d["lat"]), Lng = Convert.ToDouble(d["lng"]) });
                }
                return all;
            }
        }
        public static City ById(string id) { return All.FirstOrDefault(c => c.Id == id); }
        public static IEnumerable<City> Search(string q)
        {
            q = CityDetect.Normalize(q);
            if (q.Length == 0) return All;
            Func<City, int> rank = c =>
            {
                string n = CityDetect.Normalize(c.Name), ne = CityDetect.Normalize(c.NameEn);
                if (n == q || ne == q) return 0;
                if (n.StartsWith(q) || ne.StartsWith(q)) return 1;
                if (n.Contains(q) || ne.Contains(q)) return 2;
                if (CityDetect.Normalize(c.Country).Contains(q) || CityDetect.Normalize(c.CountryEn).Contains(q)) return 3;
                return 9;
            };
            return All.Select(c => new { c, r = rank(c) }).Where(x => x.r < 9).OrderBy(x => x.r).Select(x => x.c);
        }
    }
}
