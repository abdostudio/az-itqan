using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace AZItqan
{
    /// <summary>Win32 interop: window styles, placement, DPI, idle time and the low-level keyboard hook of the prayer screen.</summary>
    public static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_LAYERED = 0x80000;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40, SWP_NOZORDER = 0x4;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr64(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong32(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr64(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWindowLong32(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr hMon, int type, out uint x, out uint y);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO p);

        public static int GetExStyle(IntPtr h) { return IntPtr.Size == 8 ? (int)(long)GetWindowLongPtr64(h, GWL_EXSTYLE) : GetWindowLong32(h, GWL_EXSTYLE); }
        public static void SetExStyle(IntPtr h, int v) { if (IntPtr.Size == 8) SetWindowLongPtr64(h, GWL_EXSTYLE, new IntPtr(v)); else SetWindowLong32(h, GWL_EXSTYLE, v); }

        /// <summary>Make a window a tool window (no taskbar / Alt+Tab entry) that never steals focus.</summary>
        public static void MakeToolWindow(Window w, bool noActivate)
        {
            var h = new WindowInteropHelper(w).EnsureHandle();
            int s = GetExStyle(h) | WS_EX_TOOLWINDOW;
            if (noActivate) s |= WS_EX_NOACTIVATE;
            SetExStyle(h, s);
        }

        /// <summary>Scale factor (dpi/96) of the monitor that contains the centre of a pixel rectangle.</summary>
        public static double ScaleFor(Rectangle px)
        {
            try
            {
                var mon = MonitorFromPoint(new POINT(px.X + px.Width / 2, px.Y + px.Height / 2), 2);
                uint x, y;
                if (GetDpiForMonitor(mon, 0, out x, out y) == 0 && x > 0) return x / 96.0;
            }
            catch { }
            return 1.0;
        }

        /// <summary>Position a window in physical pixels (reliable across mixed-DPI monitors).</summary>
        public static void Place(Window w, int x, int y, int cx, int cy, bool topmost = true, bool show = true)
        {
            var h = new WindowInteropHelper(w).EnsureHandle();
            uint f = SWP_NOACTIVATE | (show ? SWP_SHOWWINDOW : 0u);
            SetWindowPos(h, topmost ? HWND_TOPMOST : IntPtr.Zero, x, y, cx, cy, f | (topmost ? 0u : SWP_NOZORDER));
        }

        public static void DarkTitleBar(Window w)
        {
            try { var h = new WindowInteropHelper(w).EnsureHandle(); int v = 1; DwmSetWindowAttribute(h, 20, ref v, 4); DwmSetWindowAttribute(h, 19, ref v, 4); } catch { }
        }

        /// <summary>Seconds since the last keyboard/mouse input.</summary>
        public static double IdleSeconds()
        {
            try
            {
                var i = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
                if (!GetLastInputInfo(ref i)) return 0;
                return Math.Max(0, (uint)Environment.TickCount - i.dwTime) / 1000.0;
            }
            catch { return 0; }
        }

        static readonly string[] meetingApps = { "zoom", "teams", "ms-teams", "webex", "webexmta", "skype", "slack" };
        /// <summary>True when a meeting app is the foreground window.</summary>
        public static bool InMeeting()
        {
            try
            {
                uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
                var name = Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant();
                return Array.IndexOf(meetingApps, name) >= 0 && name != "slack";
            }
            catch { return false; }
        }
    }

    /// <summary>Low-level keyboard hook that swallows the keys that could leave the prayer screen (Alt+Tab, Alt+F4, Win, Ctrl+Esc…).
    /// Ctrl+Alt+Del cannot be blocked by design; the emergency button is always available as well.</summary>
    public sealed class KeyboardBlocker : IDisposable
    {
        delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc cb, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

        [StructLayout(LayoutKind.Sequential)] struct KBDLL { public uint vk, scan, flags, time; public IntPtr extra; }
        const int WH_KEYBOARD_LL = 13, WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104, WM_KEYUP = 0x101, WM_SYSKEYUP = 0x105;
        const int VK_TAB = 9, VK_ESCAPE = 0x1B, VK_F4 = 0x73, VK_LWIN = 0x5B, VK_RWIN = 0x5C, VK_SPACE = 0x20, VK_APPS = 0x5D, VK_CONTROL = 0x11, VK_F11 = 0x7A;

        IntPtr hook; HookProc proc;   // keep the delegate alive
        public bool Active { get { return hook != IntPtr.Zero; } }

        public void Start()
        {
            if (hook != IntPtr.Zero) return;
            proc = Callback;
            try { hook = SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(Process.GetCurrentProcess().MainModule.ModuleName), 0); } catch { hook = IntPtr.Zero; }
        }
        public void Stop() { if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; } }
        public void Dispose() { Stop(); }

        IntPtr Callback(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                var k = (KBDLL)Marshal.PtrToStructure(l, typeof(KBDLL));
                bool alt = (k.flags & 0x20) != 0;
                bool ctrl = (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;
                bool block =
                    k.vk == VK_LWIN || k.vk == VK_RWIN ||
                    (alt && (k.vk == VK_TAB || k.vk == VK_F4 || k.vk == VK_ESCAPE || k.vk == VK_SPACE)) ||
                    (ctrl && k.vk == VK_ESCAPE);
                if (block) return (IntPtr)1;
            }
            return CallNextHookEx(hook, code, w, l);
        }
    }
}
