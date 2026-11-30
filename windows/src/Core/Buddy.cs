using System;
using System.Collections.Generic;
using System.Linq;

namespace AZItqan
{
    /// <summary>Prayer buddy: invite a friend to pray together over WhatsApp (link opens in the browser; QR on the prayer screen).</summary>
    public static class Buddy
    {
        static AppSettings S { get { return AppSettings.I; } }
        public static bool Enabled { get { return S.BuddyEnabled; } }
        public static string Name { get { return S.BuddyName.Trim(); } }
        /// <summary>Digits only, international format without "+" (Egyptian local numbers get 20).</summary>
        public static string Phone
        {
            get
            {
                string d = new string(S.BuddyPhone.Where(char.IsDigit).ToArray());
                if (d.StartsWith("00")) d = d.Substring(2);
                if (d.StartsWith("0") && d.Length == 11) d = "2" + d;
                return d;
            }
        }
        static readonly Rotator Rot = new Rotator("recent.buddy", 3), MotRot = new Rotator("recent.buddyMotivation", 5);

        public static string Message(Prayer p, bool friday)
        {
            string invite = L.trf(Rot.PickStr(Content.BuddyMessages), p.Arabic(friday));
            string line = L.tr(MotRot.PickStr(Content.BuddyMotivation));
            return invite + "\n«" + line + "»\n— AZ Itqan";
        }
        public static string WebUrl(string text)
        {
            return "https://wa.me/" + Phone + "?text=" + Uri.EscapeDataString(text);
        }
    }
}
