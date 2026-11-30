using System;
using Microsoft.Win32;

namespace AZItqan
{
    /// <summary>"Start with Windows" via the per-user Run key (no admin needed).</summary>
    public static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "AZ Itqan";
        public static void Apply(bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    if (on) k.SetValue(Name, "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --autostart");
                    else k.DeleteValue(Name, false);
                }
            }
            catch { }
        }
    }
}
