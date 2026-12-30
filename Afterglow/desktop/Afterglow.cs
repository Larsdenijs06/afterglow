// Afterglow voor Windows: eigen venster rond de app, met mini-speler, sneltoetsen en systeemvak.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("Afterglow")]
[assembly: AssemblyProduct("Afterglow")]
[assembly: AssemblyVersion("1.0.0.0")]

static class Native {
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool on);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int ExtractIconEx(string f, int i, IntPtr[] l, IntPtr[] s, int n);
    [DllImport("user32.dll")] public static extern bool ChangeWindowMessageFilterEx(IntPtr h, int m, int a, IntPtr p);
}

[ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ITaskbarList3 {
    void HrInit(); void AddTab(IntPtr h); void DeleteTab(IntPtr h); void ActivateTab(IntPtr h); void SetActiveAlt(IntPtr h); void MarkFullscreenWindow(IntPtr h, bool f);
    void SetProgressValue(IntPtr h, ulong a, ulong b); void SetProgressState(IntPtr h, int f); void RegisterTab(IntPtr a, IntPtr b); void UnregisterTab(IntPtr a);
    void SetTabOrder(IntPtr a, IntPtr b); void SetTabActive(IntPtr a, IntPtr b, int c);
    void ThumbBarAddButtons(IntPtr h, uint n, [MarshalAs(UnmanagedType.LPArray)] ThumbButton[] b); void ThumbBarUpdateButtons(IntPtr h, uint n, [MarshalAs(UnmanagedType.LPArray)] ThumbButton[] b);
}
[ComImport, Guid("56fdf344-fd6d-11d0-958a-006097c9a090")] class TaskbarList { }
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
struct ThumbButton { public uint mask, id, bitmap; public IntPtr icon; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string tip; public uint flags; }

class NowForm : Form { // korte melding rechtsonder, pakt nooit de focus
    readonly System.Windows.Forms.Timer life = new System.Windows.Forms.Timer(); Image art; string title = "", artist = ""; public Action Clicked;
    public NowForm() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; DoubleBuffered = true; life.Interval = 4500; life.Tick += delegate { life.Stop(); Hide(); }; Click += delegate { Hide(); if (Clicked != null) Clicked(); }; }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80; return c; } }
    public void Pop(string t, string a, Image i, Color bg, Color ink) {
        title = t; artist = a; if (art != null) art.Dispose(); art = i; BackColor = bg; ForeColor = ink; float k = (Native.GetDpiForWindow(Handle) / 96f); var wa = Screen.PrimaryScreen.WorkingArea; Size = new Size((int)(340 * k), (int)(84 * k)); Location = new Point(wa.Right - Width - (int)(16 * k), wa.Bottom - Height - (int)(16 * k));
        int r = 2; Native.DwmSetWindowAttribute(Handle, 33, ref r, 4); Invalidate(); if (!Visible) Show(); life.Stop(); life.Start();
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; int h = Height; float k = (Native.GetDpiForWindow(Handle) / 96f); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; if (art != null) g.DrawImage(art, 0, 0, h, h);
        using (var b = new SolidBrush(ForeColor)) using (var f1 = new Font("Segoe UI Semibold", 11.5f)) using (var f2 = new Font("Segoe UI", 9.5f)) using (var sf = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter }) { g.DrawString(title, f1, b, new RectangleF(h + 12 * k, 17 * k, Width - h - 22 * k, 26 * k), sf); g.DrawString(artist, f2, b, new RectangleF(h + 13 * k, 43 * k, Width - h - 23 * k, 24 * k), sf); }
    }
}

partial class MainForm : Form {
    NowForm now; string NoteFile { get { return Path.Combine(Path.GetDirectoryName(data), "melding.txt"); } }
    void ShowNow(Dictionary<string, object> m) {
        if (Form.ActiveForm != null || mini || !File.Exists(NoteFile)) return; var url = m["art"] as string; if (url == null || !url.StartsWith("https://")) return;
        ThreadPool.QueueUserWorkItem(delegate { try { byte[] raw; using (var w = new System.Net.WebClient()) raw = w.DownloadData(url); var im = Image.FromStream(new MemoryStream(raw));
            BeginInvoke((Action)delegate { if (now == null) now = new NowForm { Clicked = Reveal }; now.Pop((string)m["title"], (string)m["artist"], im, ColorTranslator.FromHtml((string)m["bg"]), ColorTranslator.FromHtml((string)m["ink"])); }); } catch { } });
    }
    static readonly int TaskbarMade = Native.RegisterWindowMessage("TaskbarButtonCreated");
    ITaskbarList3 bar; bool playing;
    static IntPtr Glyph(int k) { // knoppen onder het voorbeeld in de taakbalk
        var b = new Bitmap(32, 32); using (var g = Graphics.FromImage(b)) { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; var w = Brushes.White;
            if (k == 0) { g.FillRectangle(w, 6, 7, 3, 18); g.FillPolygon(w, new[]{ new Point(26,7), new Point(26,25), new Point(11,16) }); }
            if (k == 1) g.FillPolygon(w, new[]{ new Point(9,5), new Point(9,27), new Point(27,16) });
            if (k == 2) { g.FillRectangle(w, 8, 6, 5, 20); g.FillRectangle(w, 19, 6, 5, 20); }
            if (k == 3) { g.FillRectangle(w, 23, 7, 3, 18); g.FillPolygon(w, new[]{ new Point(6,7), new Point(6,25), new Point(21,16) }); } }
        return b.GetHicon();
    }
    ThumbButton[] Thumbs() { return new[] { new ThumbButton{ mask=14, id=1, icon=icons[0], tip="Vorige" }, new ThumbButton{ mask=14, id=2, icon=icons[playing?2:1], tip=playing?"Pauze":"Afspelen" }, new ThumbButton{ mask=14, id=3, icon=icons[3], tip="Volgende" } }; }
    static readonly IntPtr[] icons = { Glyph(0), Glyph(1), Glyph(2), Glyph(3) };
    public static readonly int ShowMsg = Native.RegisterWindowMessage("Afterglow.Show");
    const string Origin = "http://127.0.0.1:8888/";
    readonly string root = Path.GetDirectoryName(Application.ExecutablePath);
    readonly string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Afterglow", "Data");
    readonly WebView2 web = new WebView2();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly JavaScriptSerializer json = new JavaScriptSerializer(), big = new JavaScriptSerializer { MaxJsonLength = 8000000 };
    readonly string probe; Lokaal lokaal; Spook spook;
    bool quitting, stopping, mini;
    Rectangle normal; FormWindowState normalState;

    static readonly Dictionary<string, string> Types = new Dictionary<string, string> {
        {".html","text/html; charset=utf-8"},{".js","text/javascript; charset=utf-8"},{".css","text/css; charset=utf-8"},
        {".svg","image/svg+xml"},{".png","image/png"},{".ico","image/x-icon"},{".woff2","font/woff2"},{".json","application/json"} };

    public MainForm(string probeFile, bool startHidden) {
        probe = probeFile;
        Text = "Afterglow"; BackColor = Color.FromArgb(20, 18, 24);
        MinimumSize = new Size(760, 560); StartPosition = FormStartPosition.CenterScreen;
        var wa = Screen.PrimaryScreen.WorkingArea;
        Size = new Size(Math.Min(wa.Width - 80, (int)(wa.Width * .82)), Math.Min(wa.Height - 60, (int)(wa.Height * .88)));
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        web.Dock = DockStyle.Fill; web.DefaultBackgroundColor = BackColor; Controls.Add(web);
        LoadBounds();
        if (probe != null) { ShowInTaskbar = false; Opacity = 0; }
        else SetupTray();
        if (startHidden) { WindowState = FormWindowState.Minimized; Shown += delegate { Hide(); }; }
        Load += async delegate { try { await Start(); } catch (Exception e) {
            if (probe != null) { File.WriteAllText(probe, "FOUT " + e); Application.Exit(); return; }
            MessageBox.Show("Afterglow kon niet starten.\n\n" + e.Message, "Afterglow"); Application.Exit(); } };
    }

    async Task Start() {
        var opt = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
        var env = await CoreWebView2Environment.CreateAsync(null, probe != null ? probe + ".data" : data, opt);
        await web.EnsureCoreWebView2Async(env);
        var c = web.CoreWebView2;
        c.Settings.AreDefaultContextMenusEnabled = false;
        c.Settings.IsStatusBarEnabled = false;
        c.Settings.IsZoomControlEnabled = true;
        c.AddWebResourceRequestedFilter(Origin + "*", CoreWebView2WebResourceContext.All);
        c.WebResourceRequested += Serve;
        c.NewWindowRequested += delegate(object s, CoreWebView2NewWindowRequestedEventArgs e) {
            e.Handled = true;
            if (e.Uri.StartsWith("https://")) System.Diagnostics.Process.Start(e.Uri);
        };
        c.WebMessageReceived += OnMessage;
        c.DocumentTitleChanged += delegate { var t = c.DocumentTitle; Text = t; tray.Text = t.Length > 60 ? t.Substring(0, 60) : t; };
        if (probe != null) {
            c.NavigationCompleted += async delegate {
                var js = "(async()=>{const o={secure:isSecureContext,js:typeof api};for(const k of ['com.widevine.alpha','com.microsoft.playready.recommendation']){try{const a=await navigator.requestMediaKeySystemAccess(k,[{initDataTypes:['cenc'],audioCapabilities:[{contentType:'audio/mp4;codecs=\"mp4a.40.2\"'}]}]);await a.createMediaKeys();o[k]='ok'}catch(e){o[k]=String(e)}}chrome.webview.postMessage({t:'probe',v:JSON.stringify(o)})})()";
                await c.ExecuteScriptAsync(js);
            };
        } else { RegisterKeys(); spook = new Spook(delegate { SetMini(false); Reveal(); Front(); }); lokaal = new Lokaal(Post, spook.Before); lokaal.Start(); }
        web.SizeChanged += delegate { Fit(); }; c.NavigationCompleted += delegate { Fit(); }; Fit();
        c.Navigate(Origin);
    }
    void Fit() { // op een klein scherm alles iets kleiner, zodat er meer in beeld past
        if (web.CoreWebView2 == null || web.Width < 50) return; double w = web.Width / (Native.GetDpiForWindow(Handle) / 96.0), z = mini ? 1 : w > 1920 ? Math.Min(1.7, w / 1920) : Math.Max(.82, Math.Min(1, w / 1180)); // op een heel breed scherm juist groter
        if (Math.Abs(web.ZoomFactor - z) > .005) web.ZoomFactor = z;
    }

    static readonly System.Text.RegularExpressions.Regex Dz = new System.Text.RegularExpressions.Regex(@"^/dz/((?:search/(?:artist|album|track|playlist)|artist/\d+/(?:related|albums|top)|album/\d+(?:/tracks)?|playlist/\d+(?:/tracks)?|track/\d+)(?:\?[^#]*)?)$");
    void Post(object o) { try { if (web.CoreWebView2 != null) web.CoreWebView2.PostWebMessageAsJson(big.Serialize(o)); } catch { } }
    async void Forward(string path, CoreWebView2WebResourceRequestedEventArgs e) { // alleen artiestinformatie van Deezer
        var hold = e.GetDeferral(); byte[] raw = null;
        try { using (var w = new System.Net.WebClient()) raw = await w.DownloadDataTaskAsync("https://api.deezer.com/" + path); } catch { }
        try { e.Response = web.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(raw ?? new byte[0]), raw == null ? 502 : 200, raw == null ? "Error" : "OK", "Content-Type: application/json; charset=utf-8"); } finally { hold.Complete(); }
    }
    void Serve(object s, CoreWebView2WebResourceRequestedEventArgs e) {
        var dz = Dz.Match(new Uri(e.Request.Uri).PathAndQuery); if (dz.Success) { Forward(dz.Groups[1].Value, e); return; }
        var path = Uri.UnescapeDataString(new Uri(e.Request.Uri).AbsolutePath).TrimStart('/').Replace('/', '\\');
        var baseDir = Path.GetFullPath(Path.Combine(root, "app")) + "\\";
        var file = Path.GetFullPath(Path.Combine(baseDir, path));
        if (!file.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase) || !File.Exists(file)) file = baseDir + "index.html";
        if (path == "kast\\_bureau.jpg") { byte[] ach = new byte[0]; try { ach = File.ReadAllBytes(Achtergrond); } catch { } e.Response = web.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(ach), ach.Length > 0 ? 200 : 404, ach.Length > 0 ? "OK" : "Nee", "Content-Type: image/jpeg\r\nCache-Control: no-store"); return; }
        string type; if (!Types.TryGetValue(Path.GetExtension(file).ToLowerInvariant(), out type)) type = "application/octet-stream";
        e.Response = web.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(File.ReadAllBytes(file)), 200, "OK",
            "Content-Type: " + type + "\r\nCache-Control: no-store");
    }

    void OnMessage(object s, CoreWebView2WebMessageReceivedEventArgs e) {
        if (!e.Source.StartsWith(Origin)) return; // alleen berichten van de app zelf
        Dictionary<string, object> m;
        try { m = json.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson); } catch { return; }
        object t; if (m == null || !m.TryGetValue("t", out t)) return;
        switch (t as string) {
            case "probe": File.WriteAllText(probe, (string)m["v"]); Application.Exit(); break;
            case "theme": Tint((string)m["bg"], (string)m["ink"]); break;
            case "mini": SetMini(!mini); break;
            case "full": SetFull(!full); break;
            case "drag": Native.ReleaseCapture(); Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); BewaarMini(); break;
            case "state": playing = (bool)m["playing"]; if (bar != null) try { bar.ThumbBarUpdateButtons(Handle, 3, Thumbs()); } catch { } break;
            case "now": ShowNow(m); break;
            case "sp": if (lokaal != null) lokaal.Do(m); break;
            case "cli": Cli.Ask(m, Post); break;
            case "hoes": Hoes.Vraag(m, Post); break;
            case "spook": spook.Set((bool)m["on"]); break;
            case "splook": if (lokaal != null) { var _ = lokaal.Look(true); } break;
            case "show": Reveal(); break;
            case "hide": Hide(); break;
            default: ExtraBericht(t as string, m); break;
        }
    }

    static int Bgr(string hex) { var c = ColorTranslator.FromHtml(hex); return c.R | c.G << 8 | c.B << 16; }
    void Tint(string bg, string ink) {
        try {
            int b = Bgr(bg), i = Bgr(ink), dark = ColorTranslator.FromHtml(bg).GetBrightness() < .5f ? 1 : 0;
            Native.DwmSetWindowAttribute(Handle, 20, ref dark, 4);
            Native.DwmSetWindowAttribute(Handle, 35, ref b, 4);  // titelbalk
            Native.DwmSetWindowAttribute(Handle, 34, ref b, 4);  // rand
            Native.DwmSetWindowAttribute(Handle, 36, ref i, 4);  // titeltekst
            BackColor = ColorTranslator.FromHtml(bg);
        } catch { }
    }

    // Volledig scherm: de pagina vraagt erom, het venster vult dan het hele scherm (ook over de taakbalk).
    bool full; Rectangle fullFrom; FormWindowState fullState;
    void SetFull(bool on) {
        if (on == full || (on && mini)) return; full = on;
        if (on) { fullState = WindowState; fullFrom = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; WindowState = FormWindowState.Normal; FormBorderStyle = FormBorderStyle.None; Bounds = Screen.FromRectangle(fullFrom).Bounds; }
        else { FormBorderStyle = FormBorderStyle.Sizable; Bounds = fullFrom; WindowState = fullState; }
        Fit(); Run("hostFull", on ? "on" : "off");
    }

    void SetMini(bool on) {
        if (on == mini) return;
        if (on) SetFull(false);
        mini = on;
        if (on) {
            LaadMini(); normalState = WindowState; WindowState = FormWindowState.Normal; normal = Bounds;
            MinimumSize = new Size(1, 1); FormBorderStyle = FormBorderStyle.None; TopMost = true;
            ZetMini();
            int round = 2; Native.DwmSetWindowAttribute(Handle, 33, ref round, 4);
        } else {
            TopMost = false; FormBorderStyle = FormBorderStyle.Sizable; Bounds = normal;
            MinimumSize = new Size(760, 560); WindowState = normalState;
        }
        Fit(); if (on) Run("hostMiniStand", stand); Run("hostMini", on ? "on" : "off");
    }

    void Run(string fn, string arg) {
        if (web.CoreWebView2 != null) web.CoreWebView2.ExecuteScriptAsync("window." + fn + "&&window." + fn + "('" + arg + "')");
    }
    void Front() { // Windows geeft de voorgrond niet altijd zomaar weg
        var f = Native.GetForegroundWindow(); if (f == Handle) return; uint pid, me = Native.GetCurrentThreadId(), t = Native.GetWindowThreadProcessId(f, out pid);
        if (t != 0 && t != me) Native.AttachThreadInput(me, t, true); Native.SetForegroundWindow(Handle); if (t != 0 && t != me) Native.AttachThreadInput(me, t, false); Activate();
    }
    void Reveal() { Show(); if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; Activate(); }

    void SetupTray() {
        tray.Icon = Icon; tray.Text = "Afterglow"; tray.Visible = true;
        var m = new ContextMenuStrip();
        m.Items.Add("Afterglow openen", null, delegate { SetMini(false); Reveal(); });
        m.Items.Add("Mini-speler", null, delegate { Reveal(); SetMini(true); });
        m.Items.Add("-");
        m.Items.Add("Afspelen / pauze", null, delegate { Run("hostKey", "toggle"); });
        m.Items.Add("Volgende nummer", null, delegate { Run("hostKey", "next"); });
        m.Items.Add("Vorige nummer", null, delegate { Run("hostKey", "prev"); });
        m.Items.Add("Willekeurig album", null, delegate { SetMini(false); Reveal(); Run("hostKey", "roulette"); });
        m.Items.Add("-");
        var auto = new ToolStripMenuItem("Starten met Windows") { Checked = Auto };
        auto.Click += delegate { Auto = !Auto; auto.Checked = Auto; }; m.Items.Add(auto);
        var note = new ToolStripMenuItem("Melding bij een nieuw nummer") { Checked = File.Exists(NoteFile) };
        note.Click += delegate { try { if (File.Exists(NoteFile)) File.Delete(NoteFile); else File.WriteAllText(NoteFile, ""); } catch { } note.Checked = File.Exists(NoteFile); }; m.Items.Add(note);
        m.Items.Add("Afsluiten", null, delegate { Close(); });
        tray.ContextMenuStrip = m;
        tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Reveal(); };
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static bool Auto {
        get { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Afterglow") != null; }
        set { using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey)) if (value) k.SetValue("Afterglow", "\"" + Application.ExecutablePath + "\" --tray"); else k.DeleteValue("Afterglow", false); }
    }
    static readonly object[][] Keys_ = {
        new object[]{ Keys.Space, "toggle" }, new object[]{ Keys.Right, "next" }, new object[]{ Keys.Left, "prev" },
        new object[]{ Keys.H, "like" }, new object[]{ Keys.M, "mini" }, new object[]{ Keys.A, "show" } };
    void RegisterKeys() { for (int i = 0; i < Keys_.Length; i++) Native.RegisterHotKey(Handle, i + 1, 0x0001 | 0x0002 | 0x4000, (uint)(Keys)Keys_[i][0]); }

    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x0312) {
            int i = (int)m.WParam - 1;
            if (i >= 0 && i < Keys_.Length) {
                var a = (string)Keys_[i][1];
                if (a == "mini") { Reveal(); SetMini(!mini); } else if (a == "show") { SetMini(false); Reveal(); } else Run("hostKey", a);
            }
            return;
        }
        if (m.Msg == TaskbarMade && probe == null) { try { bar = (ITaskbarList3)new TaskbarList(); bar.HrInit(); bar.ThumbBarAddButtons(Handle, 3, Thumbs()); } catch { bar = null; } }
        if (m.Msg == 0x0111 && ((long)m.WParam >> 16 & 0xffff) == 0x1800) { Run("hostKey", new[]{ "", "prev", "toggle", "next" }[(int)((long)m.WParam & 3)]); return; }
        if (m.Msg == ShowMsg && ShowMsg != 0) { Reveal(); return; }
        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e) {
        if (probe == null) SaveBounds();
        if (!quitting && probe == null && (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing)) {
            e.Cancel = true; if (!stopping) { stopping = true; Hide(); StopMuziek(); } return; // eerst de muziek stil, dan pas echt weg
        }
        tray.Visible = false; StopExtra(); if (spook != null) spook.Set(false); base.OnFormClosing(e);
    }

    // Afsluiten is ook echt stoppen: Spotify op deze pc pauzeren en daarna sluiten. Reageert Spotify niet, dan sluiten we na 1,5 seconde toch.
    async void StopMuziek() {
        try { if (lokaal != null) await Task.WhenAny(lokaal.Pauze(), Task.Delay(1500)); } catch { }
        quitting = true; Close();
    }

    string BoundsFile { get { return Path.Combine(Path.GetDirectoryName(data), "venster.txt"); } }
    void SaveBounds() {
        try { var b = full ? fullFrom : mini ? normal : WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            Directory.CreateDirectory(Path.GetDirectoryName(BoundsFile));
            File.WriteAllText(BoundsFile, string.Join(",", b.X, b.Y, b.Width, b.Height, (full ? fullState : WindowState) == FormWindowState.Maximized ? 1 : 0, 1)); } catch { }
    }
    void LoadBounds() {
        try { var p = Array.ConvertAll(File.ReadAllText(BoundsFile).Split(','), int.Parse); var r = new Rectangle(p[0], p[1], p[2], p[3]);
            foreach (var sc in Screen.AllScreens) if (sc.WorkingArea.IntersectsWith(r)) { StartPosition = FormStartPosition.Manual; Bounds = r; if (p[4] == 1) WindowState = FormWindowState.Maximized; break; } } catch { }
    }
}

static class Program {
    [STAThread] static void Main(string[] args) {
        System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072;
        string probe = args.Length == 2 && args[0] == "--probe" ? args[1] : null;
        bool first; var mutex = new Mutex(true, "Afterglow.Single", out first);
        if (!first && probe == null) { Native.PostMessage((IntPtr)0xffff, MainForm.ShowMsg, IntPtr.Zero, IntPtr.Zero); return; }
        try { Native.SetProcessDpiAwarenessContext((IntPtr)(-4)); } catch { }
        Application.EnableVisualStyles();
        Application.Run(new MainForm(probe, args.Length == 1 && args[0] == "--tray"));
        GC.KeepAlive(mutex);
    }
}
