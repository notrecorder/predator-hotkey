// PSListener — user-session listener
// - WH_KEYBOARD_LL: swallow non-injected Predator scancode E0 0x75 (vk 0xFF)
// - Raw Input (UsagePage 0x88, Usage 0x01, RIDEV_INPUTSINK): report 04 85 FF
//   -> 1.5s debounce -> inject E0 0x75 (Predator-equivalent path)
// Build: csc /target:winexe /platform:x64

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

class PSListener
{
    // ---- device-specific constants (edit for other models) ----
    const ushort USAGE_PAGE = 0x88;
    const ushort USAGE = 0x01;
    const uint REPORT = 0x04FF8500;      // bytes 04 85 FF (little-endian compare)
    const uint PREDATOR_SCAN = 0x75;
    const uint PREDATOR_VK = 0xFF;
    const uint LLKHF_EXTENDED = 0x01;
    const uint LLKHF_INJECTED = 0x10;
    const int DEBOUNCE_MS = 1500;
    // ----------------------------------------------------------

    const int WM_INPUT = 0x00FF;
    const uint RID_INPUT = 0x10000003;
    const uint RIDEV_INPUTSINK = 0x100;
    const int RIM_TYPEHID = 2;
    const int WH_KEYBOARD_LL = 13;

    static string LOGDIR = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PSListener");
    static string LOGFILE = Path.Combine(LOGDIR, "listener.log");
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
            try { Directory.CreateDirectory(LOGDIR); File.AppendAllText(LOGFILE, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + s + Environment.NewLine); } catch { }
        }
    }

    static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            KBDLLHOOKSTRUCT k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
            bool injected = (k.flags & LLKHF_INJECTED) != 0;
            if (!injected && k.scanCode == PREDATOR_SCAN && k.vkCode == PREDATOR_VK && (k.flags & LLKHF_EXTENDED) != 0)
            {
                int c = Interlocked.Increment(ref swallowCount);
                if ((k.flags & 0x80) == 0) ThreadPool.QueueUserWorkItem(delegate { Log("swallow Predator E0 75 (#" + c + ")"); });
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
            if (lastFire != 0 && now - lastFire < DEBOUNCE_MS) { Log("debounce"); return; }
            lastFire = now;
            keybd_event(0, (byte)PREDATOR_SCAN, 0x01, UIntPtr.Zero);   // E0 extended down
            Thread.Sleep(30);
            keybd_event(0, (byte)PREDATOR_SCAN, 0x03, UIntPtr.Zero);   // E0 extended up
            Log("inject Predator E0 75");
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
                        if (len == 3 && 32 + len <= buf.Length && buf[32] == 0x04 && buf[33] == 0x85 && buf[34] == 0xFF)
                        {
                            Log("hit: 04 85 FF");
                            ThreadPool.QueueUserWorkItem(delegate { InjectPredator(); });
                        }
                    }
                }
            }
        }
        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    static void Main()
    {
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
                rid[0].usUsagePage = USAGE_PAGE; rid[0].usUsage = USAGE; rid[0].dwFlags = RIDEV_INPUTSINK; rid[0].hwndTarget = hwnd;
                rawOk = RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
            }
            Log("start hook=" + (hookHandle != IntPtr.Zero) + " hwnd=0x" + hwnd.ToInt64().ToString("X") + " raw=" + rawOk);
            MSG msg;
            while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0) { TranslateMessage(ref msg); DispatchMessage(ref msg); }
            GC.KeepAlive(hookProc); GC.KeepAlive(wndProc);
        }
    }
}
