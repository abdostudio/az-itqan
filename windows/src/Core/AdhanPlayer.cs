using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;

namespace AZItqan
{
    /// <summary>Plays the bundled adhan clips (adhan\*.m4a next to the exe) with WPF MediaPlayer.</summary>
    public static class AdhanPlayer
    {
        public class Voice { public string Id, Name; public string[] Clips; }
        public static List<Voice> Voices { get { return new List<Voice> {
            new Voice { Id = "adhan-1", Name = L.tr("أذان ١ — مغاربي"), Clips = new[] { "v1-open" } },
            new Voice { Id = "adhan-2", Name = L.tr("أذان ٢ — هادي"), Clips = new[] { "v2-open", "v2-hayya", "v2-close" } },
            new Voice { Id = "adhan-3", Name = L.tr("أذان ٣ — المسجد النبوي"), Clips = new[] { "v3-open", "v3-hayya", "v3-close" } } }; } }
        public static string Credits { get { return L.tr("أصوات الأذان من Wikimedia Commons: أذان ١ ملكية عامة (B9)، أذان ٢ Atcovi ‏(CC BY-SA 4.0)، أذان ٣ ejaz215 ‏(CC BY 3.0). اتقصّ منها أجزاء قصيرة."); } }

        static MediaPlayer player; static string lastClip; static readonly Random rnd = new Random();
        public static bool IsPlaying { get; private set; }

        public static void Play(AppSettings s)
        {
            if (!s.SoundEnabled) return;
            Stop();
            try
            {
                string name = s.SoundName;
                if (name == "beep") { System.Media.SystemSounds.Asterisk.Play(); return; }
                var pool = name == "adhan-mix" ? Voices.SelectMany(v => v.Clips).ToList() : (Voices.FirstOrDefault(v => v.Id == name) ?? Voices[0]).Clips.ToList();
                var fresh = pool.Where(c => c != lastClip).ToList(); if (fresh.Count == 0) fresh = pool;
                string clip = fresh[rnd.Next(fresh.Count)]; lastClip = clip;
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "adhan", clip + ".m4a");
                if (!File.Exists(path)) { System.Media.SystemSounds.Asterisk.Play(); return; }
                player = new MediaPlayer();
                player.Volume = Math.Max(0, Math.Min(1, s.AdhanVolume));
                player.MediaEnded += (a, b) => { IsPlaying = false; };
                player.MediaFailed += (a, b) => { IsPlaying = false; };
                player.Open(new Uri(path, UriKind.Absolute));
                player.Play(); IsPlaying = true;
            }
            catch { IsPlaying = false; }
        }

        public static void Stop()
        {
            try { if (player != null) { player.Stop(); player.Close(); player = null; } } catch { }
            IsPlaying = false;
        }
    }
}
