// Mijn kast op het bureaublad: een venster tussen de achtergrond en de pictogrammen, per beeldscherm aan of uit.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

static class Wand {
    public delegate bool EnumP(IntPtr h, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Re, B; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr na, string c, string n);
    [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
    [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetParent(IntPtr c, IntPtr p);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr na, int x, int y, int cx, int cy, uint f);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetLong(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetLong(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint k, byte a, uint f);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumP f, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(int a, int b, string p, int f);
}

class MuurForm : Form {
    public readonly WebView2 web = new WebView2(); public readonly Screen Op; public bool Rust;
    public MuurForm(Icon i, Screen s) { Op = s; Icon = i; Text = "Afterglow, Mijn kast"; BackColor = Color.FromArgb(20, 12, 8); FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Bounds = s.Bounds; web.Dock = DockStyle.Fill; web.DefaultBackgroundColor = BackColor; Controls.Add(web); }
    protected override bool ShowWithoutActivation { get { return true; } }
    // Windows 11 24H2 heeft voor de laag achter de pictogrammen een andere opbouw dan oudere versies.
    public bool Achter() {
        IntPtr prog = Wand.FindWindow("Progman", null), uit; if (prog == IntPtr.Zero) return false;
        Wand.SendMessageTimeout(prog, 0x052C, (IntPtr)0xD, (IntPtr)1, 0, 1000, out uit);
        IntPtr pict = Wand.FindWindowEx(prog, IntPtr.Zero, "SHELLDLL_DefView", null), ouder = prog, na = pict; bool nieuw = pict != IntPtr.Zero && Wand.FindWindowEx(prog, IntPtr.Zero, "WorkerW", null) != IntPtr.Zero;
        if (!nieuw) { IntPtr werk = IntPtr.Zero; Wand.EnumWindows(delegate(IntPtr h, IntPtr l) { if (Wand.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) { var w = Wand.FindWindowEx(IntPtr.Zero, h, "WorkerW", null); if (w != IntPtr.Zero) werk = w; } return true; }, IntPtr.Zero); if (werk == IntPtr.Zero) return false; ouder = werk; na = IntPtr.Zero; }
        long st = (long)Wand.GetLong(Handle, -16); st = (st & ~0x80000000L) | 0x40000000L; Wand.SetLong(Handle, -16, (IntPtr)st);
        if (nieuw) { Wand.SetLong(Handle, -20, (IntPtr)((long)Wand.GetLong(Handle, -20) | 0x80000)); Wand.SetLayeredWindowAttributes(Handle, 0, 255, 2); }
        if (Wand.SetParent(Handle, ouder) == IntPtr.Zero && Marshal.GetLastWin32Error() != 0) return false;
        var v = SystemInformation.VirtualScreen; Wand.SetWindowPos(Handle, na, Op.Bounds.X - v.X, Op.Bounds.Y - v.Y, Op.Bounds.Width, Op.Bounds.Height, 0x10 | 0x20 | 0x40);
        if (nieuw) { var ww = Wand.FindWindowEx(prog, IntPtr.Zero, "WorkerW", null); if (ww != IntPtr.Zero) Wand.SetWindowPos(ww, (IntPtr)1, 0, 0, 0, 0, 0x13); }
        return true;
    }
}

partial class MainForm {
    readonly List<MuurForm> muren = new List<MuurForm>(); readonly HashSet<string> dichtOp = new HashSet<string>(); bool muurAan, muurGelezen; int muurWeg; string muurData; System.Windows.Forms.Timer muurKlok;
    string MuurFile { get { return Path.Combine(Path.GetDirectoryName(data), "muur.txt"); } }
    string DichtFile { get { return Path.Combine(Path.GetDirectoryName(data), "muur-schermen.txt"); } }
    public static string Achtergrond { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper"); } }
    void MuurStand(bool fout) { Post(new { t = "muur", aan = muurAan, fout = fout, lijst = Screen.AllScreens.Select((s, i) => new { id = s.DeviceName, nr = i + 1, aan = !dichtOp.Contains(s.DeviceName) }).ToArray() }); }
    void MuurBericht(string t, Dictionary<string, object> m) {
        if (t == "muurklaar") { // de pagina is geladen: stond de kast op je bureaublad, dan komt hij terug
            if (!muurGelezen) { muurGelezen = true; try { foreach (var r in File.ReadAllLines(DichtFile)) dichtOp.Add(r); } catch { } Microsoft.Win32.SystemEvents.DisplaySettingsChanged += MuurOpnieuw; if (File.Exists(MuurFile)) { ZetMuur(true); return; } }
            MuurStand(false); }
        else if (t == "muur") ZetMuur(Ja(m, "on"));
        else if (t == "muurop") { var id = Str(m, "id"); if (!Screen.AllScreens.Any(s => s.DeviceName == id)) return; if (Ja(m, "on")) dichtOp.Remove(id); else dichtOp.Add(id); try { File.WriteAllLines(DichtFile, dichtOp.ToArray()); } catch { } if (muurAan) ZetMuur(true); else MuurStand(false); }
        else if (t == "muurdata") { muurData = big.Serialize(m); foreach (var f in muren) NaarMuur(f, muurData); }
    }
    static void NaarMuur(MuurForm f, string s) { try { if (s != null && f.web.CoreWebView2 != null) f.web.CoreWebView2.PostWebMessageAsJson(s); } catch { } }
    void RuimMuren() { foreach (var f in muren.ToList()) { muren.Remove(f); f.web.Dispose(); f.Close(); } }
    async void ZetMuur(bool aan) {
        bool was = muurAan || muren.Count > 0; muurAan = aan; try { if (aan) File.WriteAllText(MuurFile, "aan"); else File.Delete(MuurFile); } catch { }
        RuimMuren(); if (!aan) { if (was) Wand.SystemParametersInfo(20, 0, null, 0); MuurStand(false); return; } if (muurKlok == null) { muurKlok = new System.Windows.Forms.Timer { Interval = 1500 }; muurKlok.Tick += delegate { MuurZuinig(); }; } muurKlok.Start(); MuurStand(false);
        var op = Screen.AllScreens.Where(s => !dichtOp.Contains(s.DeviceName)).ToList(); if (op.Count == 0) op.Add(Screen.PrimaryScreen);
        foreach (var s in op) {
            var f = new MuurForm(Icon, s); muren.Add(f);
            try { f.Show(); if (!f.Achter()) throw new Exception("geen plek"); await f.web.EnsureCoreWebView2Async(web.CoreWebView2.Environment); if (!muren.Contains(f)) continue; var c = f.web.CoreWebView2; c.Settings.AreDefaultContextMenusEnabled = false; c.Settings.IsStatusBarEnabled = false; c.Settings.AreDevToolsEnabled = false;
                c.AddWebResourceRequestedFilter(Origin + "*", CoreWebView2WebResourceContext.All); c.WebResourceRequested += Serve; c.NewWindowRequested += delegate(object o, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
                c.WebMessageReceived += delegate(object o, CoreWebView2WebMessageReceivedEventArgs e) { if (e.Source.StartsWith(Origin)) NaarMuur(f, muurData); }; c.Navigate(Origin + "kast/muur.html");
            } catch { muren.Remove(f); if (!f.IsDisposed) f.Close(); }
        }
        if (muurAan && muren.Count == 0) { muurAan = false; try { File.Delete(MuurFile); } catch { } MuurStand(true); }
    }
    // Andere beeldschermen, of Verkenner is opnieuw gestart: de kast opnieuw neerzetten.
    void MuurOpnieuw(object s, EventArgs e) { if (!muurAan || IsDisposed) return; try { BeginInvoke((Action)async delegate { await Task.Delay(1500); if (muurAan) ZetMuur(true); }); } catch { } }
    void StopMuur() { Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= MuurOpnieuw; if (muurKlok != null) muurKlok.Stop(); bool was = muren.Count > 0; muurAan = false; RuimMuren(); if (was) Wand.SystemParametersInfo(20, 0, null, 0); }
    // Ligt er een groot venster over het bureaublad, dan staat de kast daar stil. Dat scheelt stroom.
    void MuurZuinig() {
        if (muren.Count == 0) return; if (muren.Any(f => f.IsDisposed || !f.IsHandleCreated || !Wand.IsWindow(f.Handle))) { if (++muurWeg > 1) { muurWeg = 0; muurKlok.Stop(); MuurOpnieuw(null, null); } return; } muurWeg = 0; var dicht = new HashSet<string>(); var eigen = muren.Select(f => f.Handle).ToList();
        Wand.EnumWindows(delegate(IntPtr h, IntPtr l) { if (!Wand.IsWindowVisible(h) || Wand.IsIconic(h) || eigen.Contains(h)) return true; int c; if (Wand.DwmGetWindowAttribute(h, 14, out c, 4) == 0 && c != 0) return true; var n = new StringBuilder(64); Wand.GetClassName(h, n, 64); var k = n.ToString(); if (k == "Progman" || k == "WorkerW" || k == "Shell_TrayWnd" || ((long)Wand.GetLong(h, -20) & 0x20) != 0) return true;
            Wand.R r; if (!Wand.GetWindowRect(h, out r)) return true; foreach (var s in Screen.AllScreens) { var a = s.WorkingArea; if (r.L <= a.Left + 8 && r.T <= a.Top + 8 && r.Re >= a.Right - 8 && r.B >= a.Bottom - 8) dicht.Add(s.DeviceName); } return true; }, IntPtr.Zero);
        foreach (var f in muren) { bool rust = dicht.Contains(f.Op.DeviceName); if (rust != f.Rust) { f.Rust = rust; NaarMuur(f, big.Serialize(new { t = "rust", on = rust })); } }
    }
}
