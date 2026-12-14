using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace AZItqan
{
    /// <summary>The island's colours (IslandTheme.swift). It always starts pure black at the top so it stays one piece with the
    /// screen edge, then settles into the chosen shade; every dark shade keeps white text readable.</summary>
    public sealed class IslandTheme
    {
        public string Id, Name; public uint Mid, End, Glow;
        public bool IsLight { get { return Id == "light"; } }

        public static List<IslandTheme> Presets
        {
            get
            {
                return new List<IslandTheme>
                {
                    new IslandTheme { Id = "az", Name = L.tr("كحلي AZ"), Mid = AZ.NavyHex, End = 0x1B2670, Glow = 0x5968F3 },
                    new IslandTheme { Id = "light", Name = L.tr("أبيض"), Mid = 0xFFFFFF, End = 0xF1F3FA, Glow = AZ.RoyalHex },
                    new IslandTheme { Id = "royal", Name = L.tr("أزرق ملكي"), Mid = 0x04215E, End = 0x0043AC, Glow = 0x6EA0FF },
                    new IslandTheme { Id = "lime", Name = L.tr("ليموني الليل"), Mid = 0x0A1730, End = 0x26400F, Glow = AZ.LimeHex },
                    new IslandTheme { Id = "emerald", Name = L.tr("زمرد"), Mid = 0x04231F, End = 0x0A4F40, Glow = 0x5EEAD4 },
                    new IslandTheme { Id = "dawn", Name = L.tr("فجر"), Mid = 0x17103A, End = 0x40308C, Glow = 0xB7A6FF },
                    new IslandTheme { Id = "maghrib", Name = L.tr("مغرب"), Mid = 0x231030, End = 0x6A2C3E, Glow = 0xFFAE86 },
                    new IslandTheme { Id = "gold", Name = L.tr("ذهبي"), Mid = 0x17130A, End = 0x4E3B10, Glow = AZ.GoldHex },
                    new IslandTheme { Id = "black", Name = L.tr("أسود أنيق"), Mid = 0x07090E, End = 0x151A26, Glow = 0x8A94AD },
                };
            }
        }

        static IslandTheme current; static string currentKey;
        /// <summary>Lets the snapshot mode show a theme without touching the saved settings.</summary>
        public static IslandTheme Override;
        /// <summary>The chosen theme (cached until the setting changes).</summary>
        public static IslandTheme Current
        {
            get
            {
                if (Override != null) return Override;
                var s = AppSettings.I; string key = s.IslandThemeId + "|" + s.IslandColorA + "|" + s.IslandColorB + "|" + Lang.Code;
                if (current != null && key == currentKey) return current;
                currentKey = key;
                current = s.IslandThemeId == "custom" ? Custom(s.IslandColorA, s.IslandColorB) : (Presets.FirstOrDefault(p => p.Id == s.IslandThemeId) ?? Presets[0]);
                return current;
            }
        }

        public static IslandTheme Custom(int a, int b)
        {
            return new IslandTheme { Id = "custom", Name = L.tr("لونك"), Mid = Darkened(a, 0.09), End = Darkened(b, 0.20), Glow = (uint)b };
        }

        /// <summary>Scales a picked colour down until its brightness leaves white text readable.</summary>
        static uint Darkened(int hex, double limit)
        {
            double r = ((hex >> 16) & 0xFF) / 255.0, g = ((hex >> 8) & 0xFF) / 255.0, b = (hex & 0xFF) / 255.0;
            double light = 0.2126 * r + 0.7152 * g + 0.0722 * b;
            if (light > limit) { double k = limit / light; r *= k; g *= k; b *= k; }
            return (uint)(((int)Math.Round(r * 255) << 16) | ((int)Math.Round(g * 255) << 8) | (int)Math.Round(b * 255));
        }

        /// <summary>One colour per tab of the open island (today, report, giving, rahim, himma in the Mac's tab ids).</summary>
        public static uint Section(int tab)
        {
            if (Current.IsLight)
            {
                switch (tab) { case 1: return 0x0E7268; case 2: return 0x8A6100; case 3: return 0xB0432F; case 4: return 0x5B3FC4; default: return AZ.RoyalHex; }
            }
            switch (tab) { case 1: return 0x5EEAD4; case 2: return AZ.GoldHex; case 3: return 0xFF9E8A; case 4: return 0x9DB0FF; default: return AZ.LimeHex; }
        }
    }

    /// <summary>Text and accent colours of the open island, the app windows and the prayer screen. The dark themes keep the AZ
    /// values; the white one swaps them for deep blues. The closed island never uses these: it stays black.</summary>
    public static class Ink
    {
        public static bool Light { get { return IslandTheme.Current.IsLight; } }
        const uint Dark = 0x0B1436;

        public static uint TextHex { get { return Light ? Dark : 0xFFFFFF; } }
        public static uint MutedHex { get { return Light ? 0x58607F : AZ.MutedHex; } }
        public static uint AccentHex { get { return Light ? AZ.RoyalHex : AZ.LimeHex; } }
        public static uint OnAccentHex { get { return Light ? 0xFFFFFF : AZ.NavyHex; } }
        public static uint GoldHex { get { return Light ? 0x8A6100 : AZ.GoldHex; } }
        public static uint VioletHex { get { return Light ? 0x4352D9u : 0x5968F3u; } }
        public static uint SkyHex { get { return Light ? 0x2A5BC7u : 0x7FA8FFu; } }

        public static Brush Text { get { return AZ.B(TextHex); } }
        public static Brush Muted { get { return AZ.B(MutedHex); } }
        public static Brush Accent { get { return AZ.B(AccentHex); } }
        public static Brush OnAccent { get { return AZ.B(OnAccentHex); } }
        public static Brush Gold { get { return AZ.B(GoldHex); } }
        public static Brush Violet { get { return AZ.B(VioletHex); } }
        public static Brush Sky { get { return AZ.B(SkyHex); } }
        /// <summary>A faint layer over the background: white on dark themes, navy on white.</summary>
        public static Brush Wash(double o) { return Light ? AZ.B(Dark, o * 0.7) : AZ.B(0xFFFFFF, o); }
        public static Color WashC(double o) { return Light ? AZ.C(Dark, o * 0.7) : AZ.C(0xFFFFFF, o); }
        public static Brush Line { get { return Wash(0.10); } }

        /// <summary>A soft tint, deepened on white so it stays readable.</summary>
        public static uint Deepen(uint hex)
        {
            if (!Light) return hex;
            uint r = ((hex >> 16) & 0xFF) * 55 / 100, g = ((hex >> 8) & 0xFF) * 55 / 100, b = (hex & 0xFF) * 55 / 100;
            return (r << 16) | (g << 8) | b;
        }

        public static LinearGradientBrush AccentGradient
        {
            get
            {
                var g = Light ? new LinearGradientBrush(AZ.C(AZ.RoyalHex), AZ.C(0x2F6BEB), 0) : new LinearGradientBrush(AZ.C(AZ.LimeHex), AZ.C(0x9CF06B), 0);
                g.Freeze(); return g;
            }
        }
        public static LinearGradientBrush GoldGradient
        {
            get { var g = Light ? new LinearGradientBrush(AZ.C(0x8A6100), AZ.C(0xA87B10), 0) : new LinearGradientBrush(AZ.C(AZ.GoldHex), AZ.C(AZ.LimeHex), 0); g.Freeze(); return g; }
        }
        public static LinearGradientBrush Card
        {
            get { var g = Light ? new LinearGradientBrush(AZ.C(Dark, 0.055), AZ.C(Dark, 0.03), 45) : new LinearGradientBrush(AZ.C(0xFFFFFF, 0.09), AZ.C(0xFFFFFF, 0.03), 45); g.Freeze(); return g; }
        }
        /// <summary>Background of the app's own windows and the prayer screen, in the chosen theme.</summary>
        public static LinearGradientBrush Window
        {
            get
            {
                var t = IslandTheme.Current;
                if (t.Id == "az") return AZ.Vertical(AZ.NightHex, AZ.NavyHex, 0x1B2570);
                if (t.IsLight) return AZ.Vertical(0xFFFFFF, 0xF3F5FC, 0xE6EAF8);
                return AZ.Vertical(0x05060A, t.Mid, t.End);
            }
        }
        /// <summary>Drop-down lists and other small floating panels.</summary>
        public static Brush Popup { get { return Light ? AZ.B(0xFFFFFF) : AZ.B(AZ.InkHex); } }

        /// <summary>The open island: black at the top, then the theme's two shades (white-ish for the white theme).</summary>
        public static Color[] IslandStops(bool open)
        {
            var t = IslandTheme.Current;
            if (!open) return new[] { Colors.Black, Colors.Black, Colors.Black };
            return new[] { t.IsLight ? Colors.White : Colors.Black, AZ.C(t.Mid), AZ.C(t.End) };
        }
    }
}
