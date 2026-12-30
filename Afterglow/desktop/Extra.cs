// Alles rond het venster dat er later bij kwam: mini-speler in standen, tweede scherm, bureaublad in de kleur van de hoes en Philips Hue.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

static class Bureau { // het bureaublad kleurt mee; de oude achtergrond komt altijd terug
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SystemParametersInfo(int a, int b, string p, int f);
    static string Map { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Afterglow"); } }
    static string Oud { get { return Path.Combine(Map, "bureaublad-oud.txt"); } }
    static string Nu { get { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")) return k == null ? "" : k.GetValue("WallPaper") as string ?? ""; } }
    static bool VanOns(string p) { return p.StartsWith(Path.Combine(Map, "bureaublad-"), StringComparison.OrdinalIgnoreCase); }
    static readonly object slot = new object(); static int beurt;
    public static bool Bezig { get { return File.Exists(Oud); } }
    public static void Zet(string data) {
        lock (slot) try {
            int i = data.IndexOf("base64,", StringComparison.Ordinal); if (i < 0) return; var raw = Convert.FromBase64String(data.Substring(i + 7)); Directory.CreateDirectory(Map); var nu = Nu;
            if (!File.Exists(Oud)) { // eerst een kopie van je eigen achtergrond: een diavoorstelling of Spotlight wijst soms naar een bestand dat verdwijnt
                var kopie = Path.Combine(Map, "eigen-achtergrond.jpg"); try { File.Copy(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper"), kopie, true); } catch { } File.WriteAllText(Oud, VanOns(nu) ? "" : nu); }
            var f = Path.Combine(Map, "bureaublad-" + (beurt++ % 2) + ".jpg"); using (var im = Image.FromStream(new MemoryStream(raw))) im.Save(f, ImageFormat.Jpeg); SystemParametersInfo(20, 0, f, 3);
        } catch { }
    }
    public static void Terug() {
        lock (slot) try { if (!File.Exists(Oud)) return; var p = File.ReadAllText(Oud).Trim(); var kopie = Path.Combine(Map, "eigen-achtergrond.jpg"); if (p != "" && !File.Exists(p) && File.Exists(kopie)) p = kopie; if (SystemParametersInfo(20, 0, p, 3)) File.Delete(Oud); } catch { }
    }
}

static class Hue { // de lampen: alleen naar een brug in huis
    static string Haal(string methode, string url, string body) { var r = (HttpWebRequest)WebRequest.Create(url); r.Method = methode; r.Timeout = 6000; r.ReadWriteTimeout = 6000; r.Proxy = null; if (body != null) { var b = Encoding.UTF8.GetBytes(body); r.ContentType = "application/json"; r.ContentLength = b.Length; using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length); } using (var a = r.GetResponse()) using (var l = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) return l.ReadToEnd(); }
    static readonly System.Text.RegularExpressions.Regex Ip = new System.Text.RegularExpressions.Regex(@"^(10\.\d{1,3}|192\.168|172\.(1[6-9]|2\d|3[01])|169\.254)\.\d{1,3}\.\d{1,3}$"), Id = new System.Text.RegularExpressions.Regex("^[A-Za-z0-9-]{1,80}$");
    static string S(Dictionary<string, object> m, string k) { object o; return m.TryGetValue(k, out o) && o != null ? Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture) : ""; }
    public static void Vraag(Dictionary<string, object> m, Action<object> post) {
        ThreadPool.QueueUserWorkItem(delegate {
            string id = S(m, "id"), uit = "";
            try { string doe = S(m, "doe"), ip = S(m, "ip"), wie = S(m, "wie"), kamer = S(m, "kamer"); bool huis = Ip.IsMatch(ip), ken = Id.IsMatch(wie);
                if (doe == "zoek") uit = Haal("GET", "https://discovery.meethue.com/", null);
                else if (doe == "koppel" && huis) uit = Haal("POST", "http://" + ip + "/api", "{\"devicetype\":\"afterglow#pc\"}");
                else if (doe == "kamers" && huis && ken) uit = Haal("GET", "http://" + ip + "/api/" + wie + "/groups", null);
                else if (doe == "kamer" && huis && ken && Id.IsMatch(kamer)) uit = Haal("GET", "http://" + ip + "/api/" + wie + "/groups/" + kamer, null);
                else if (doe == "zet" && huis && ken && Id.IsMatch(kamer)) uit = Haal("PUT", "http://" + ip + "/api/" + wie + "/groups/" + kamer + "/action", S(m, "body"));
            } catch { } post(new { t = "hue", id = id, d = uit });
        });
    }
}

class SchermForm : Form { // los venster met alleen Nu speelt, op een ander beeldscherm
    public readonly WebView2 web = new WebView2();
    public SchermForm(Icon i) { Text = "Afterglow, tweede scherm"; Icon = i; BackColor = Color.FromArgb(20, 18, 24); web.Dock = DockStyle.Fill; web.DefaultBackgroundColor = BackColor; Controls.Add(web); StartPosition = FormStartPosition.Manual; MinimumSize = new Size(480, 320); }
    public void Plaats(Screen s, bool vol) { if (vol) { FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Normal; Bounds = s.Bounds; } else { FormBorderStyle = FormBorderStyle.Sizable; var w = s.WorkingArea; Bounds = new Rectangle(w.X + w.Width / 8, w.Y + w.Height / 8, w.Width * 3 / 4, w.Height * 3 / 4); } }
}

partial class MainForm {
    Discord discord; Geluid geluid; Afstand afstand; SchermForm scherm; string laatsteScherm; string stand = "strook";
    readonly Dictionary<string, Point> plekken = new Dictionary<string, Point>();
    static string Str(Dictionary<string, object> m, string k) { object o; return m.TryGetValue(k, out o) ? o as string ?? "" : ""; }
    static bool Ja(Dictionary<string, object> m, string k) { object o; return m.TryGetValue(k, out o) && o is bool && (bool)o; }
    void PostUi(object o) { try { BeginInvoke((Action)delegate { Post(o); }); } catch { } }

    void ExtraBericht(string t, Dictionary<string, object> m) {
        switch (t) {
            case "discord": if (discord == null) discord = new Discord(PostUi); if (Ja(m, "on")) discord.Zet(m); else discord.Stop(); break;
            case "luister": if (geluid == null) geluid = new Geluid(delegate(double b, double mi, double h) { PostUi(new { t = "geluid", b = b, m = mi, h = h }); }); geluid.Zet(Ja(m, "on")); break;
            case "bureau": { var d = Str(m, "beeld"); ThreadPool.QueueUserWorkItem(delegate { if (d == "") Bureau.Terug(); else Bureau.Zet(d); }); break; }
            case "hue": Hue.Vraag(m, PostUi); break;
            case "afstand": if (afstand == null) afstand = new Afstand(Path.Combine(root, "app", "afstand.html"), PostUi); afstand.Zet(m); break;
            case "antwoord": if (afstand != null) afstand.Antwoord(m); break;
            case "ministand": MiniStand(Str(m, "v")); break;
            case "scherm": if (Ja(m, "on")) OpenScherm(); else if (scherm != null) scherm.Close(); break;
            case "schermdata": laatsteScherm = big.Serialize(m); NaarScherm(); break;
            default: MuurBericht(t, m); break;
        }
    }
    void StopExtra() { StopMuur(); if (discord != null) discord.Stop(); if (geluid != null) geluid.Zet(false); if (afstand != null) afstand.Stop(); if (scherm != null) scherm.Close(); Bureau.Terug(); }

    // ---------- mini-speler in standen: strook, plaat, knoppen of tekst. Elke stand onthoudt zijn eigen plek
    string MiniFile { get { return Path.Combine(Path.GetDirectoryName(data), "mini.txt"); } }
    Size MiniMaat() { float k = Native.GetDpiForWindow(Handle) / 96f; int w = 400, h = 132; if (stand == "plaat") { w = 190; h = 190; } if (stand == "knoppen") { w = 220; h = 286; } if (stand == "tekst") { w = 620; h = 64; } return new Size((int)(w * k), (int)(h * k)); }
    void LaadMini() { try { foreach (var r in File.ReadAllLines(MiniFile)) { var p = r.Split(','); if (p.Length == 1) stand = p[0]; else plekken[p[0]] = new Point(int.Parse(p[1]), int.Parse(p[2])); } } catch { } }
    void BewaarMini() { if (!mini) return; plekken[stand] = Location; try { var l = new List<string> { stand }; foreach (var p in plekken) l.Add(p.Key + "," + p.Value.X + "," + p.Value.Y); File.WriteAllLines(MiniFile, l.ToArray()); } catch { } }
    void ZetMini() {
        Size = MiniMaat(); Point p; var wa = Screen.FromControl(this).WorkingArea; int r = (int)(20 * Native.GetDpiForWindow(Handle) / 96f);
        bool ken = plekken.TryGetValue(stand, out p), zicht = false; if (ken) foreach (var s in Screen.AllScreens) if (s.WorkingArea.Contains(new Point(p.X + Width / 2, p.Y + Height / 2))) zicht = true;
        Location = zicht ? p : new Point(wa.Right - Width - r, wa.Bottom - Height - r);
    }
    void MiniStand(string v) { if (Array.IndexOf(new[] { "strook", "plaat", "knoppen", "tekst" }, v) < 0) return; BewaarMini(); stand = v; if (mini) { ZetMini(); BewaarMini(); } Run("hostMiniStand", stand); }

    // ---------- tweede scherm
    async void OpenScherm() {
        if (scherm != null) { scherm.Activate(); return; }
        try {
            var hier = Screen.FromControl(this); Screen daar = null; foreach (var s in Screen.AllScreens) if (s.DeviceName != hier.DeviceName) { daar = s; break; }
            var f = scherm = new SchermForm(Icon); f.Plaats(daar ?? hier, daar != null); f.FormClosed += delegate { scherm = null; f.web.Dispose(); Post(new { t = "scherm", stand = "dicht" }); }; f.Show(); await f.web.EnsureCoreWebView2Async(web.CoreWebView2.Environment); if (scherm != f) return; var c = f.web.CoreWebView2;
            c.Settings.AreDefaultContextMenusEnabled = false; c.Settings.IsStatusBarEnabled = false; c.AddWebResourceRequestedFilter(Origin + "*", CoreWebView2WebResourceContext.All); c.WebResourceRequested += Serve; c.NewWindowRequested += delegate(object s, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
            c.WebMessageReceived += delegate(object s, CoreWebView2WebMessageReceivedEventArgs e) { if (!e.Source.StartsWith(Origin)) return; Dictionary<string, object> m; try { m = json.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson); } catch { return; } if (m == null) return; var t = Str(m, "t"); if (t == "klaar") NaarScherm(); if (t == "dicht") f.Close(); if (t == "groot") f.Plaats(Screen.FromControl(f), f.FormBorderStyle != FormBorderStyle.None); };
            c.Navigate(Origin + "scherm.html"); Post(new { t = "scherm", stand = daar == null ? "venster" : "vol" });
        } catch { if (scherm != null) scherm.Close(); }
    }
    void NaarScherm() { try { if (scherm != null && laatsteScherm != null && scherm.web.CoreWebView2 != null) scherm.web.CoreWebView2.PostWebMessageAsJson(laatsteScherm); } catch { } }
}
