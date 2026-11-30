using System;
using System.Collections;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace AZItqan
{
    /// <summary>Thin wrapper over the framework's JavaScriptSerializer (no extra NuGet).</summary>
    public static class Json
    {
        static JavaScriptSerializer Ser() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 64 }; }
        public static object Parse(string s) { return Ser().DeserializeObject(s); }
        public static string Write(object o) { return Ser().Serialize(o); }
        public static T Read<T>(string s) { return Ser().Deserialize<T>(s); }

        public static Dictionary<string, object> Dict(object o) { return o as Dictionary<string, object> ?? new Dictionary<string, object>(); }
        public static List<object> List(object o)
        {
            var l = new List<object>();
            var e = o as IEnumerable;
            if (e != null && !(o is string)) foreach (var x in e) l.Add(x);
            return l;
        }
        public static string S(object o) { return o as string ?? ""; }
        public static int I(object o, int def = 0)
        {
            if (o is int) return (int)o;
            if (o is long) return (int)(long)o;
            if (o is decimal) return (int)(decimal)o;
            if (o is double) return (int)(double)o;
            int r; return o != null && int.TryParse(o.ToString(), out r) ? r : def;
        }
    }
}
