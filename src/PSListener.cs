// PSListener v3 — user-session listener (no binary modification)
// - WH_KEYBOARD_LL: swallow non-injected Predator scancode (default E0 0x75 / vk 0xFF)
// - Raw Input (RIDEV_INPUTSINK): configured usage page/usage, report bytes (default 04 85 FF)
//   -> debounce -> inject the Predator scancode (Predator-equivalent path)
// Config: config.ini next to the exe, or %LOCALAPPDATA%\PSListener\config.ini
// Build: csc /target:winexe /platform:x64

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

class PSListener
{
    const int WM_INPUT = 0x00FF;
    const uint RID_INPUT = 0x10000003;
    const uint RIDEV_INPUTSINK = 0x100;
    const int RIM_TYPEHID = 2;
    const int WH_KEYBOARD_LL = 13;
    const uint LLKHF_EXTENDED = 0x01;
    const uint LLKHF_INJECTED = 0x10;

    // defaults; overridden by config.ini
    static ushort UsagePage = 0x88;
    static ushort Usage = 0x01;
    static byte[] Report = new byte[] { 0x04, 0x85, 0xFF };
    static uint PredatorScan = 0x75;
    static uint PredatorVk = 0xFF;
    static int DebounceMs = 1500;
    static bool SwallowEnabled = true;

    static string BASE = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PSListener");
    static string LOGFILE = Path.Combine(BASE, "listener.log");
    static readonly object logLock = new object();
    static readonly object fireLock = new object();
    static long lastFire = 0;
    static int swallowCount = 0;
    static IntPtr hookHandle = IntPtr.Zero;

    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTDEVICE { public ushort usUsagePage; public ushort usUsage; public uint dwFlags; public IntPtr hwndTarget; }
    [StructLayout(LayoutKind.Sequential)]
    struct WNDCLASS { public uint style; public IntPtr lpfnWndProc; public int cbClsExtra; public int cbWndExtra; public IntPtr hInstance; public IntPtr hIcon; public IntPtr hCursor; public IntPtr hbrBackground; public IntPtr lpszMenuName; public IntPtr lpszClassName; }
    [StructLayout(LayoutKind.Sequential)]
    struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int ptX; public int ptY; }
    [StructLayout(LayoutKind.Sequential)]
    struct KBDLLHOOKSTRUCT { public uint vkCode; public uint scanCode; public uint flags; public uint time; public IntPtr dwExtraInfo; }
    delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    delegate IntPtr HookProcDelegate(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", SetLastError = true)] static extern ushort RegisterClass(ref WNDCLASS lpWndClass);
    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(uint exStyle, IntPtr cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices([In] RAWINPUTDEVICE[] devices, uint num, uint size);
    [DllImport("user32.dll", SetLastError = true)] static extern uint GetRawInputData(IntPtr hRawInput, uint command, IntPtr data, ref uint size, uint headerSize);
    [DllImport("user32.dll", SetLastError = true)] static extern uint GetRawInputData(IntPtr hRawInput, uint command, [Out] byte[] data, ref uint size, uint headerSize);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int idHook, HookProcDelegate lpfn, IntPtr hMod, uint threadId);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG msg, IntPtr hWnd, uint min, uint max);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG msg);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG msg);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);

    static void Log(string s)
    {
        lock (logLock)
        {
            try { Directory.CreateDirectory(BASE); File.AppendAllText(LOGFILE, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + s + Environment.NewLine); } catch { }
        }
    }

    static void LoadConfig()
    {
        string[] candidates = new string[] { Path.Combine(BASE, "config.ini"), Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.ini") };
        string path = null;
        foreach (var c in candidates) if (File.Exists(c)) { path = c; break; }
        if (path == null) { Log("config: defaults"); return; }
        var map = new Dictionary<string, string>();
        foreach (var line in File.ReadAllLines(path))
        {
            var t = line.Trim();
            if (t.Length == 0 || t.StartsWith(";") || t.StartsWith("#")) continue;
            int eq = t.IndexOf('=');
            if (eq <= 0) continue;
            map[t.Substring(0, eq).Trim().ToLower()] = t.Substring(eq + 1).Trim();
        }
        try
        {
            if (map.ContainsKey("usage_page")) UsagePage = (ushort)ParseNum(map["usage_page"]);
            if (map.ContainsKey("usage")) Usage = (ushort)ParseNum(map["usage"]);
            if (map.ContainsKey("report")) Report = ParseBytes(map["report"]);
            if (map.ContainsKey("predator_scan")) PredatorScan = (uint)ParseNum(map["predator_scan"]);
            if (map.ContainsKey("predator_vk")) PredatorVk = (uint)ParseNum(map["predator_vk"]);
            if (map.ContainsKey("debounce_ms")) DebounceMs = (int)ParseNum(map["debounce_ms"]);
            if (map.ContainsKey("swallow")) SwallowEnabled = map["swallow"] != "0";
            Log("config loaded: " + path);
        }
        catch (Exception e) { Log("config error: " + e.Message + " (using partial defaults)"); }
    }

    static long ParseNum(string s)
    {
        s = s.Trim();
        if (s.StartsWith("0x") || s.StartsWith("0X")) return Convert.ToInt64(s.Substring(2), 16);
        return Convert.ToInt64(s);
    }
    static byte[] ParseBytes(string s)
    {
        var parts = s.Split(new[] { ' ', ',', '-' }, StringSplitOptions.RemoveEmptyEntries);
        var b = new byte[parts.Length];
        for (int i = 0; i < parts.Length; i++) b[i] = (byte)ParseNum(parts[i]);
        return b;
    }

    static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && SwallowEnabled)
        {
            KBDLLHOOKSTRUCT k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
            bool injected = (k.flags & LLKHF_INJECTED) != 0;
            if (!injected && k.scanCode == PredatorScan && k.vkCode == PredatorVk && (k.flags & LLKHF_EXTENDED) != 0)
            {
                int c = Interlocked.Increment(ref swallowCount);
                if ((k.flags & 0x80) == 0) ThreadPool.QueueUserWorkItem(delegate { Log("swallow Predator E0 " + PredatorScan.ToString("X2") + " (#" + c + ")"); });
                return new IntPtr(1);
            }
        }
        return CallNextHookEx(hookHandle, nCode, wParam, lParam);
    }

    static void InjectPredator()
    {
        lock (fireLock)
        {
            long now = DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond;
            if (lastFire != 0 && now - lastFire < DebounceMs) { Log("debounce"); return; }
            lastFire = now;
            keybd_event(0, (byte)PredatorScan, 0x01, UIntPtr.Zero);
            Thread.Sleep(30);
            keybd_event(0, (byte)PredatorScan, 0x03, UIntPtr.Zero);
            Log("inject Predator E0 " + PredatorScan.ToString("X2"));
        }
    }

    static IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_INPUT)
        {
            uint size = 0;
            GetRawInputData(lParam, RID_INPUT, IntPtr.Zero, ref size, 24);
            if (size > 0 && size < 4096)
            {
                byte[] buf = new byte[size];
                if (GetRawInputData(lParam, RID_INPUT, buf, ref size, 24) == size)
                {
                    if (BitConverter.ToInt32(buf, 0) == RIM_TYPEHID && buf.Length >= 32)
                    {
                        int len = BitConverter.ToInt32(buf, 24) * BitConverter.ToInt32(buf, 28);
                        if (len == Report.Length && 32 + len <= buf.Length)
                        {
                            bool match = true;
                            for (int i = 0; i < Report.Length; i++) if (buf[32 + i] != Report[i]) { match = false; break; }
                            if (match)
                            {
                                Log("hit: " + BitConverter.ToString(Report).Replace("-", " "));
                                ThreadPool.QueueUserWorkItem(delegate { InjectPredator(); });
                            }
                        }
                    }
                }
            }
        }
        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    static void Main()
    {
        LoadConfig();
        bool createdNew;
        using (var mtx = new Mutex(true, "PSListenerMutex", out createdNew))
        {
            if (!createdNew) return;
            HookProcDelegate hookProc = HookCallback;
            WndProcDelegate wndProc = WndProc;
            hookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, hookProc, GetModuleHandle(null), 0);
            var wc = new WNDCLASS();
            wc.lpfnWndProc = Marshal.GetFunctionPointerForDelegate(wndProc);
            wc.lpszClassName = Marshal.StringToHGlobalUni("PSListenerClass");
            wc.hInstance = GetModuleHandle(null);
            ushort atom = RegisterClass(ref wc);
            IntPtr hwnd = atom != 0 ? CreateWindowEx(0, (IntPtr)atom, "PSListener", 0, 0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero) : IntPtr.Zero;
            bool rawOk = false;
            if (hwnd != IntPtr.Zero)
            {
                var rid = new RAWINPUTDEVICE[1];
                rid[0].usUsagePage = UsagePage; rid[0].usUsage = Usage; rid[0].dwFlags = RIDEV_INPUTSINK; rid[0].hwndTarget = hwnd;
                rawOk = RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
            }
            Log("v3 start hook=" + (hookHandle != IntPtr.Zero) + " hwnd=0x" + hwnd.ToInt64().ToString("X") + " raw=" + rawOk + " page=0x" + UsagePage.ToString("X") + " usage=0x" + Usage.ToString("X"));
            MSG msg;
            while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0) { TranslateMessage(ref msg); DispatchMessage(ref msg); }
            GC.KeepAlive(hookProc); GC.KeepAlive(wndProc);
        }
    }
}
