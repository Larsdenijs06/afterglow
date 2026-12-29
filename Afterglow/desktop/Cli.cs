// Spotify's eigen bedieningsprogramma (spotify_cli.exe, zit bij de Spotify-app) gebruiken: zoeken, afspelen, bibliotheek, wachtrij.
// Alleen vaste opdrachten met gecontroleerde Spotify-links worden doorgelaten.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

static class Cli {
    static readonly string Exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\spotify_cli.exe");
    static readonly SemaphoreSlim gate = new SemaphoreSlim(4);
    static readonly string[] Allowed = { "me", "play", "pause", "resume", "next", "previous", "search", "lookup", "status", "now-playing", "queue list", "queue add", "library list", "library contains", "library add", "library remove", "playlist get", "playlist create", "playlist add", "playlist remove", "playlist update", "devices list", "devices transfer" };
    static readonly Regex Uri = new Regex(@"^spotify:(track|album|playlist|artist|episode|show|audiobook):[A-Za-z0-9]{8,40}$"), Flag = new Regex(@"^--(type|limit|offset|fields|positions|position|description|name|public|private|format|no-tracks|device)$");
    static bool? there;
    public static bool Ok { get { if (there == null) { try { there = (File.GetAttributes(Exe) & FileAttributes.Directory) == 0; } catch { there = false; } } return there.Value; } }

    // Regels van Windows voor het doorgeven van woorden met spaties en aanhalingstekens.
    static string Quote(string s) {
        if (s.Length > 0 && s.IndexOfAny(new[] { ' ', '\t', '\n', '"' }) < 0) return s; var b = new StringBuilder("\""); int slash = 0;
        foreach (var c in s) { if (c == '\\') { slash++; continue; } if (c == '"') { b.Append('\\', slash * 2 + 1); slash = 0; b.Append(c); continue; } b.Append('\\', slash); slash = 0; b.Append(c); }
        return b.Append('\\', slash * 2).Append('"').ToString();
    }
    static bool Fine(string[] a) {
        if (a.Length == 0 || a.Length > 130 || a.Any(x => x == null || x.Length > 400 || x.IndexOf('\0') >= 0)) return false;
        int skip = Allowed.Contains(a[0]) ? 1 : a.Length > 1 && Allowed.Contains(a[0] + " " + a[1]) ? 2 : 0; if (skip == 0) return false;
        for (int i = skip; i < a.Length; i++) { if (a[i].StartsWith("--") ? !Flag.IsMatch(a[i]) : a[i].StartsWith("-")) return false; if (a[i].StartsWith("spotify:") && !Uri.IsMatch(a[i])) return false; }
        return true;
    }
    public static async Task<KeyValuePair<bool, string>> Run(params string[] args) {
        var no = new KeyValuePair<bool, string>(false, ""); if (!Ok || !Fine(args)) return no; await gate.WaitAsync();
        try {
            var i = new ProcessStartInfo(Exe, string.Join(" ", args.Select(Quote))) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
            using (var p = Process.Start(i)) {
                p.StandardInput.Close(); var o = p.StandardOutput.ReadToEndAsync(); var e = p.StandardError.ReadToEndAsync(); var all = Task.WhenAll(o, e);
                if (await Task.WhenAny(all, Task.Delay(15000)) != all) { try { p.Kill(); } catch { } return no; }
                p.WaitForExit(2000); return new KeyValuePair<bool, string>(p.HasExited && p.ExitCode == 0, o.Result);
            }
        } catch { return no; } finally { gate.Release(); }
    }
    // Vraag vanuit de app: { id, a: [woorden] }.
    public static async void Ask(Dictionary<string, object> m, Action<object> send) {
        object id, a; m.TryGetValue("id", out id); m.TryGetValue("a", out a); var l = a as IEnumerable; var w = l == null || a is string ? new string[0] : l.Cast<object>().Select(x => Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        var r = await Run(w); try { send(new { t = "clidone", id = id, has = Ok, ok = r.Key, o = r.Value }); } catch { }
    }
}
