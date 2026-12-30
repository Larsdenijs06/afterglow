// De Spotify-app op deze pc rechtstreeks bedienen en volgen, via de mediabediening van Windows. Werkt zonder Spotify's server.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Media;
using Windows.Media.Control;

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDeviceEnumerator { int a(); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice d); }
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice { [PreserveSig] int Activate(ref Guid id, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISessionManager2 { int a(); int b(); [PreserveSig] int GetSessionEnumerator(out ISessionEnumerator e); }
[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISessionEnumerator { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
[ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISession2 { int a(); int b(); int c(); int d(); int e(); int f(); int g(); int h(); int i(); int j(); int k(); [PreserveSig] int GetProcessId(out uint pid); }
[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISimpleVolume { [PreserveSig] int SetMasterVolume(float v, ref Guid ctx); [PreserveSig] int GetMasterVolume(out float v); }

class Lokaal {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    static readonly Regex Ok = new Regex(@"^spotify:(track|album|playlist|artist|episode):[A-Za-z0-9]{8,40}$|^spotify:search:[A-Za-z0-9%._~-]{1,300}$");
    readonly Action<object> send; readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 500 };
    GlobalSystemMediaTransportControlsSessionManager man; string key = "", last = ""; int beat; bool busy; DateTime fast;

    readonly Func<bool> before;
    public Lokaal(Action<object> send, Func<bool> before = null) { this.send = send; this.before = before; timer.Tick += async delegate { if (timer.Interval < 500 && DateTime.Now > fast) timer.Interval = 500; await Look(false); }; }
    public async void Start() { try { man = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); timer.Start(); } catch { } }

    GlobalSystemMediaTransportControlsSession Session() {
        if (man == null) return null;
        foreach (var s in man.GetSessions()) if (s.SourceAppUserModelId.IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0) return s;
        return null;
    }

    public async Task Pauze() { // alleen als het echt speelt
        try { var s = Session(); if (s != null && s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) await s.TryPauseAsync(); } catch { }
    }

    public async Task Look(bool force) {
        if (busy) return; busy = true;
        try {
            var s = Session();
            if (s == null) { if (last != "geen" || force) { last = "geen"; key = ""; send(new { t = "sp", on = false }); } return; }
            var info = s.GetPlaybackInfo(); var line = s.GetTimelineProperties(); bool play = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var p = await s.TryGetMediaPropertiesAsync(); if (string.IsNullOrEmpty(p.Title)) return;
            
            string k = p.Title + "|" + p.Artist + "|" + p.AlbumTitle, now = k + play + info.IsShuffleActive + info.AutoRepeatMode; bool nieuw = k != key;
            if (!force && !nieuw && now == last && ++beat < 4) return; beat = 0; last = now;
            string art = null;
            if (nieuw || force) { try { if (p.Thumbnail != null) using (var r = await p.Thumbnail.OpenReadAsync()) using (var m = new MemoryStream()) { await r.AsStreamForRead().CopyToAsync(m); if (m.Length < 3000000) art = "data:" + (r.ContentType ?? "image/jpeg").Split(',')[0] + ";base64," + Convert.ToBase64String(m.ToArray()); } } catch { } key = k; }
            var pos = line.Position; if (play) { var gone = DateTimeOffset.Now - line.LastUpdatedTime; if (gone > TimeSpan.Zero && gone < TimeSpan.FromHours(3)) pos += gone; } if (pos > line.EndTime) pos = line.EndTime; // pas na het inlezen van de hoes, anders loopt de tijd daarop achter
            send(new { t = "sp", on = true, cli = Cli.Ok, playing = play, title = p.Title, artist = p.Artist, album = p.AlbumTitle, pos = pos.TotalMilliseconds, dur = line.EndTime.TotalMilliseconds, shuffle = info.IsShuffleActive == true, repeat = info.AutoRepeatMode == MediaPlaybackAutoRepeatMode.Track ? "track" : info.AutoRepeatMode == MediaPlaybackAutoRepeatMode.List ? "context" : "off", vol = Volume(-1), art = art });
        } catch { } finally { busy = false; }
    }

    public async void Do(Dictionary<string, object> m) {
        object id; m.TryGetValue("id", out id); bool ok = false;
        try {
            var a = (string)m["a"]; object v; m.TryGetValue("v", out v); var s = Session();
            if (a == "open" || a == "start") { fast = DateTime.Now.AddSeconds(6); timer.Interval = 120; ok = a == "open" ? Open((string)v) : await Start((string)v); } else if (a == "look") { await Look(false); ok = true; }
            else if (a == "vol") ok = Volume(Convert.ToInt32(v)) >= 0;
            else if (s != null) switch (a) {
                case "play": ok = await s.TryPlayAsync(); break;
                case "pause": ok = await s.TryPauseAsync(); break;
                case "next": ok = await s.TrySkipNextAsync(); break;
                case "prev": ok = await s.TrySkipPreviousAsync(); break;
                case "seek": ok = await s.TryChangePlaybackPositionAsync(TimeSpan.FromMilliseconds(Convert.ToDouble(v)).Ticks); break;
                case "shuffle": ok = await s.TryChangeShuffleActiveAsync((bool)v); break;
                case "repeat": ok = await s.TryChangeAutoRepeatModeAsync((string)v == "track" ? MediaPlaybackAutoRepeatMode.Track : (string)v == "context" ? MediaPlaybackAutoRepeatMode.List : MediaPlaybackAutoRepeatMode.None); break;
            }
        } catch { }
        send(new { t = "spdone", id = id, ok = ok });
        if (Convert.ToString(m["a"]) == "look") return; await Task.Delay(Convert.ToString(m["a"]) == "start" ? 40 : 250); await Look(false);
    }

    // Via Spotify's eigen bediening: snel, begint altijd bij het goede nummer en raakt geen venster aan. Lukt dat niet, dan vraagt de app het via de link (open).
    async Task<bool> Start(string uri) { return uri != null && Ok.IsMatch(uri) && System.Diagnostics.Process.GetProcessesByName("Spotify").Length > 0 && (await Cli.Run("play", uri)).Key; }
    static bool IsSpotify(IntPtr h) { uint pid; GetWindowThreadProcessId(h, out pid); try { using (var p = Process.GetProcessById((int)pid)) return p.ProcessName.Equals("Spotify", StringComparison.OrdinalIgnoreCase); } catch { return false; } }
    // Een nummer starten zonder dat het Spotify-venster voor je werk springt.
    bool Open(string uri) {
        if (uri == null || !Ok.IsMatch(uri)) return false;
        var front = GetForegroundWindow(); bool mine = !IsSpotify(front), open = false;
        foreach (var p in Process.GetProcessesByName("Spotify")) { if (p.MainWindowHandle != IntPtr.Zero && !IsIconic(p.MainWindowHandle)) open = true; p.Dispose(); }
        bool hid = before != null && before(); // Spook houdt het venster dan al weg
        try { using (Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Minimized })) { } } catch { return false; }
        if (mine && !hid) Back(front, open); return true;
    }
    async void Back(IntPtr front, bool open) {
        for (int i = 0; i < 25; i++) { await Task.Delay(120); var h = GetForegroundWindow(); if (h == front || !IsSpotify(h)) continue; if (!open) ShowWindow(h, 7); SetForegroundWindow(front); if (open) return; }
    }

    // Volume van alleen Spotify, zoals in de volumemixer. v < 0 is aflezen; geeft -1 als Spotify geen geluid heeft openstaan.
    static int Volume(int v) {
        int found = -1;
        try {
            IDevice d; object o; ISessionEnumerator e; int n; if (((IDeviceEnumerator)new DeviceEnumerator()).GetDefaultAudioEndpoint(0, 1, out d) != 0) return -1;
            var g = typeof(ISessionManager2).GUID; if (d.Activate(ref g, 23, IntPtr.Zero, out o) != 0 || ((ISessionManager2)o).GetSessionEnumerator(out e) != 0) return -1; e.GetCount(out n);
            for (int i = 0; i < n; i++) {
                object x; if (e.GetSession(i, out x) != 0) continue; uint pid; if (((ISession2)x).GetProcessId(out pid) != 0 || pid == 0) continue;
                try { using (var p = Process.GetProcessById((int)pid)) if (!p.ProcessName.Equals("Spotify", StringComparison.OrdinalIgnoreCase)) continue; } catch { continue; }
                var z = Guid.Empty; float f; if (v >= 0) ((ISimpleVolume)x).SetMasterVolume(Math.Min(100, v) / 100f, ref z); if (((ISimpleVolume)x).GetMasterVolume(out f) == 0) found = (int)Math.Round(f * 100);
            }
        } catch { } return found;
    }
}
