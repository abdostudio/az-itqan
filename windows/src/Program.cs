using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;

namespace AZItqan
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "--snapshot")
            {
                Lang.Init();
                var shots = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                shots.Startup += (s, e) => Snapshots.Run(System.IO.Path.GetFullPath(args[1]));
                shots.Run();
                return;
            }

            // Single instance: a new launch closes the old one and takes over.
            bool created;
            var mutex = new Mutex(true, "AZItqan.SingleInstance.v1", out created);
            if (!created)
            {
                try
                {
                    foreach (var p in Process.GetProcessesByName("AZ Itqan").Where(x => x.Id != Process.GetCurrentProcess().Id))
                    { try { p.Kill(); p.WaitForExit(3000); } catch { } }
                }
                catch { }
                try { mutex.WaitOne(4000); } catch (AbandonedMutexException) { } catch { }
            }
            Lang.Init();
            var forcedTheme = Environment.GetEnvironmentVariable("AZ_THEME");   // test aid, like AZ_LANG
            if (!string.IsNullOrEmpty(forcedTheme)) IslandTheme.Override = IslandTheme.Presets.FirstOrDefault(x => x.Id == forcedTheme);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += (s, e) => { AppLog.Write("UI exception: " + e.Exception); e.Handled = true; };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => AppLog.Write("Fatal: " + e.ExceptionObject);
            var controller = new AppController();
            app.Startup += (s, e) => controller.Start(args);
            app.Exit += (s, e) => controller.Dispose();
            app.Run();
            GC.KeepAlive(mutex);
        }
    }

    public static class AppLog
    {
        public static void Write(string s)
        {
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(Kv.Dir, "log.txt"), DateTime.Now.ToString("s") + " " + s + Environment.NewLine); } catch { }
        }
    }
}
