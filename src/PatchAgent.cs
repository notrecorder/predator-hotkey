// PatchAgent — AcerQAAgent KeyEvent send suppression (5 bytes)
// check:  E8 67 74 D0 FF  (call FUN_1400A7E30)  @ 0x39FDC4
// patch:  31 C0 90 90 90  (xor eax,eax; nop;nop;nop)
// usage:  PatchAgent.exe            -> check & patch if original
//         PatchAgent.exe --restore <backup.exe>  -> restore backup file
// Build: csc /target:exe /platform:x64

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

class PatchAgent
{
    const string TARGET = @"C:\Windows\System32\AcerQAAgent.exe";
    const long SITE_OFF = 0x39FDC4;
    static string LOGDIR = @"C:\ProgramData\PSListener";
    static string LOGFILE = Path.Combine(LOGDIR, "patch.log");
    static readonly byte[] ORIG = new byte[] { 0xE8, 0x67, 0x74, 0xD0, 0xFF };
    static readonly byte[] PATCH = new byte[] { 0x31, 0xC0, 0x90, 0x90, 0x90 };

    static void Log(string s)
    {
        try { Directory.CreateDirectory(LOGDIR); File.AppendAllText(LOGFILE, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + s + Environment.NewLine); } catch { }
    }
    static bool Eq(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true;
    }
    static void Run(string exe, string args)
    {
        try { var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }); p.WaitForExit(20000); }
        catch (Exception e) { Log(exe + " failed: " + e.Message); }
    }
    static void Sc(string args) { Run("sc.exe", args); }

    static void StopAndWait()
    {
        Sc("stop AcerQAAgentSvis");
        for (int i = 0; i < 40; i++)
        {
            if (Process.GetProcessesByName("AcerQAAgent").Length == 0) break;
            Thread.Sleep(250);
        }
        Log("agent procs left: " + Process.GetProcessesByName("AcerQAAgent").Length);
    }

    static void FixAcl()
    {
        Run("takeown.exe", "/f \"" + TARGET + "\" /a");
        Run("icacls.exe", "\"" + TARGET + "\" /grant *S-1-5-32-544:F");
        Run("icacls.exe", "\"" + TARGET + "\" /grant *S-1-5-18:F");
    }

    static void Main(string[] args)
    {
        if (!File.Exists(TARGET)) { Log("target missing"); return; }

        if (args.Length >= 2 && args[0] == "--restore")
        {
            string backup = args[1];
            if (!File.Exists(backup)) { Log("backup missing: " + backup); return; }
            FixAcl(); StopAndWait();
            try { File.Copy(backup, TARGET, true); Log("restored from " + backup); }
            catch (Exception e) { Log("restore failed: " + e.Message); }
            finally { Sc("start AcerQAAgentSvis"); }
            return;
        }

        byte[] head = new byte[5];
        using (var fs = new FileStream(TARGET, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { fs.Seek(SITE_OFF, SeekOrigin.Begin); fs.Read(head, 0, 5); }
        Log("check bytes: " + BitConverter.ToString(head).Replace("-", " "));
        if (Eq(head, PATCH)) { Log("already patched"); return; }
        if (!Eq(head, ORIG)) { Log("unknown build/offset - skip (manual check)"); return; }

        FixAcl(); StopAndWait();
        try
        {
            using (var fs = new FileStream(TARGET, FileMode.Open, FileAccess.Write, FileShare.ReadWrite)) { fs.Seek(SITE_OFF, SeekOrigin.Begin); fs.Write(PATCH, 0, 5); }
            Log("patched: 31 C0 90 90 90");
        }
        catch (Exception e) { Log("write failed: " + e.Message); }
        finally { Sc("start AcerQAAgentSvis"); Thread.Sleep(1200); }
    }
}
