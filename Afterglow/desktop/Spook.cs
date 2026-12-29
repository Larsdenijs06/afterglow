// Spotify op de achtergrond houden: het venster blijft verborgen zolang Afterglow draait, en wie Spotify opent, krijgt Afterglow.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

class Spook {
    delegate void WinEvent(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
    delegate bool Each(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr mod, WinEvent f, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each f, IntPtr p);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool LockSetForegroundWindow(uint c);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint f);

    readonly Action reveal; readonly WinEvent keep; IntPtr h1, h2, front, clear; DateTime own, started = DateTime.Now; bool on; string who = "Spotify";
    readonly Dictionary<uint, bool> names = new Dictionary<uint, bool>(); DateTime cleaned = DateTime.Now; readonly HashSet<IntPtr> hidden = new HashSet<IntPtr>();
    readonly System.Windows.Forms.Timer after = new System.Windows.Forms.Timer { Interval = 3000 };
    public Spook(Action reveal, string name = "Spotify") { this.reveal = reveal; who = name; keep = Seen; after.Tick += delegate { after.Stop(); LockSetForegroundWindow(2); Clear(false); }; }
    public bool On { get { return on; } }

    public void Set(bool v) {
        if (v == on) return; on = v;
        if (on) { h1 = SetWinEventHook(3, 3, IntPtr.Zero, keep, 0, 0, 2); h2 = SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, keep, 0, 0, 2); foreach (var h in Windows()) if (IsWindowVisible(h)) Away(h); }
        else { UnhookWinEvent(h1); UnhookWinEvent(h2); after.Stop(); LockSetForegroundWindow(2); Clear(false); foreach (var h in hidden) if (IsWindow(h)) ShowWindow(h, 7); hidden.Clear(); }
    }
    // Vlak voordat Afterglow zelf een nummer in Spotify start: venster doorzichtig en geen voorrang, zodat je niets ziet knipperen.
    public bool Before() {
        if (!on) return false; var f = GetForegroundWindow(); if (!Main(f)) front = f; own = DateTime.Now; var l = Windows(); if (l.Count == 0) own = own.AddSeconds(20); else { clear = l[0]; Clear(true); }
        LockSetForegroundWindow(1); after.Stop(); after.Start(); return true;
    }
    void Clear(bool see) {
        if (clear == IntPtr.Zero || !IsWindow(clear)) return; int s = GetWindowLong(clear, -20);
        if (see) { SetWindowLong(clear, -20, s | 0x80000); SetLayeredWindowAttributes(clear, 0, 0, 2); } else { SetLayeredWindowAttributes(clear, 0, 255, 2); SetWindowLong(clear, -20, s & ~0x80000); clear = IntPtr.Zero; }
    }
    void Away(IntPtr h) { hidden.Add(h); ShowWindow(h, 0); }
    void Seen(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time) {
        if (obj != 0 || h == IntPtr.Zero || !on || !Main(h)) return;
        bool mine = DateTime.Now - own < TimeSpan.FromSeconds(5), see = IsWindowVisible(h); if (mine) Back(); if (!see) return; Away(h);
        if (!mine && DateTime.Now - started > TimeSpan.FromSeconds(3)) reveal();
    }
    // Een verborgen Spotify mag nooit de toetsenbord-aandacht houden: geef die terug aan het venster waarin je bezig was.
    bool giving;
    async void Back() {
        if (giving) return; giving = true;
        try { for (int i = 0; i < 12; i++) { var h = GetForegroundWindow(); if (front != IntPtr.Zero && IsWindow(front) && h != front && Main(h)) Focus(h); await Task.Delay(i < 4 ? 40 : 120); } } finally { giving = false; }
    }
    void Focus(IntPtr now) {
        if (SetForegroundWindow(front) && GetForegroundWindow() == front) return; uint x, me = GetCurrentThreadId(), it = GetWindowThreadProcessId(now, out x);
        if (AttachThreadInput(me, it, true)) { SetForegroundWindow(front); AttachThreadInput(me, it, false); }
    }
    bool Main(IntPtr h) {
        uint pid; GetWindowThreadProcessId(h, out pid); if (DateTime.Now - cleaned > TimeSpan.FromSeconds(20)) { names.Clear(); cleaned = DateTime.Now; } bool yes;
        if (!names.TryGetValue(pid, out yes)) { try { using (var p = Process.GetProcessById((int)pid)) yes = p.ProcessName.Equals(who, StringComparison.OrdinalIgnoreCase); } catch { } names[pid] = yes; }
        if (!yes || GetAncestor(h, 2) != h || GetWindow(h, 4) != IntPtr.Zero) return false; if (hidden.Contains(h)) return true;
        var t = new StringBuilder(80); GetWindowText(h, t, 80); if (t.Length == 0) return false; if (who != "Spotify") return true; var c = new StringBuilder(60); GetClassName(h, c, 60); return c.ToString().StartsWith("Chrome_WidgetWin");
    }
    List<IntPtr> Windows() { var l = new List<IntPtr>(); EnumWindows(delegate(IntPtr h, IntPtr p) { if (Main(h)) l.Add(h); return true; }, IntPtr.Zero); return l; }
}
