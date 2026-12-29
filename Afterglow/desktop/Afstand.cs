// Een klein webservertje voor in huis: je telefoon als afstandsbediening, en gasten die nummers aanvragen.
// Staat standaard uit. Zonder de geheime code in het adres krijg je niets te zien. Alle beslissingen neemt de app zelf (pc.js).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

class Afstand {
    const int Poort = 8890, Max = 8192; readonly string pagina; readonly Action<object> post; readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 2000000 };
    readonly ConcurrentDictionary<string, TaskCompletionSource<string>> wacht = new ConcurrentDictionary<string, TaskCompletionSource<string>>(); TcpListener luister; string baas = "", gast = ""; int nr, open;
    public Afstand(string pagina, Action<object> post) { this.pagina = pagina; this.post = post; }

    static bool Code(string s) { return s != null && System.Text.RegularExpressions.Regex.IsMatch(s, "^[A-Za-z0-9]{16,40}$"); }
    static string Tekst(Dictionary<string, object> m, string k) { object o; return m.TryGetValue(k, out o) ? o as string ?? "" : ""; }
    public void Zet(Dictionary<string, object> m) {
        baas = Tekst(m, "baas"); gast = Tekst(m, "gast"); if (!Code(baas)) baas = ""; if (!Code(gast)) gast = ""; if (baas == "" && gast == "") { Stop(); Meld("uit", ""); return; }
        if (luister == null) try { var l = new TcpListener(IPAddress.Any, Poort); l.Start(20); luister = l; Neem(l); } catch { luister = null; Meld("bezet", ""); return; }
        Meld("aan", Adres());
    }
    void Meld(string s, string a) { post(new { t = "afstand", stand = s, adres = a }); }
    public void Stop() { var l = luister; luister = null; if (l != null) try { l.Stop(); } catch { } }
    public void Antwoord(Dictionary<string, object> m) { TaskCompletionSource<string> w; if (wacht.TryRemove(Tekst(m, "id"), out w)) { object d; m.TryGetValue("d", out d); w.TrySetResult(json.Serialize(d)); } }

    static string Adres() { // het adres in huis, van de verbinding die ook naar buiten kan
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) { if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue; var p = n.GetIPProperties(); bool uit = false; foreach (var g in p.GatewayAddresses) if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) uit = true; if (!uit) continue;
            foreach (var u in p.UnicastAddresses) if (u.Address.AddressFamily == AddressFamily.InterNetwork && Thuis(u.Address)) return "http://" + u.Address + ":" + Poort + "/"; }
        return "";
    }
    static bool Thuis(IPAddress a) { if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4(); if (IPAddress.IsLoopback(a)) return true; var b = a.GetAddressBytes(); return b.Length == 4 && (b[0] == 10 || (b[0] == 192 && b[1] == 168) || (b[0] == 172 && b[1] >= 16 && b[1] < 32) || (b[0] == 169 && b[1] == 254)); }

    async void Neem(TcpListener l) {
        while (luister == l) { TcpClient c = null; try { c = await l.AcceptTcpClientAsync(); } catch { } if (c == null) { if (luister != l) return; await Task.Delay(500); continue; }
            var ip = ((IPEndPoint)c.Client.RemoteEndPoint).Address; if (!Thuis(ip) || Volatile.Read(ref open) > 60) { c.Close(); continue; } var _ = Task.Run(async delegate { Interlocked.Increment(ref open); try { await Doe(c, ip.ToString()); } catch { } finally { Interlocked.Decrement(ref open); c.Close(); } }); }
    }
    static async Task<int> Lees(NetworkStream s, byte[] b, int o, int n) { var t = s.ReadAsync(b, o, n); if (await Task.WhenAny(t, Task.Delay(8000)) != t) throw new IOException(); return await t; }

    async Task Doe(TcpClient c, string ip) {
        c.SendTimeout = 8000; var s = c.GetStream(); var b = new byte[Max * 2]; int n = 0, eind = -1;
        while (eind < 0) { if (n >= Max) return; int k = await Lees(s, b, n, Max - n); if (k == 0) return; n += k; for (int i = 3; i < n; i++) if (b[i] == 10 && b[i - 1] == 13 && b[i - 2] == 10 && b[i - 3] == 13) { eind = i + 1; break; } }
        var kop = Encoding.ASCII.GetString(b, 0, eind).Split(new[] { "\r\n" }, StringSplitOptions.None); var r = kop[0].Split(' '); if (r.Length < 3) return; int len = 0; bool js = false;
        foreach (var h in kop) { if (h.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) int.TryParse(h.Substring(15).Trim(), out len); if (h.StartsWith("Content-Type:", StringComparison.OrdinalIgnoreCase)) js = h.IndexOf("application/json", StringComparison.OrdinalIgnoreCase) > 0; }
        var deel = r[1].Split('?')[0].Trim('/').Split('/'); string wie = baas != "" && Gelijk(deel[0], baas) ? "baas" : gast != "" && Gelijk(deel[0], gast) ? "gast" : null; if (wie == null) { await Terug(s, 404, "text/plain; charset=utf-8", "Hier is niets te zien."); return; }
        if (r[0] == "GET" && deel.Length == 1) { await Terug(s, 200, "text/html; charset=utf-8", File.ReadAllText(pagina)); return; }
        if (r[0] != "POST" || deel.Length != 2 || deel[1] != "vraag" || !js || len <= 0 || len > Max) { await Terug(s, 400, "text/plain; charset=utf-8", "Dat kan niet."); return; }
        while (n < eind + len) { int k = await Lees(s, b, n, Math.Min(b.Length - n, eind + len - n)); if (k == 0) return; n += k; }
        object d; try { d = json.DeserializeObject(Encoding.UTF8.GetString(b, eind, len)); } catch { d = null; } if (!(d is Dictionary<string, object>)) { await Terug(s, 400, "text/plain; charset=utf-8", "Dat kan niet."); return; }
        var id = "a" + Interlocked.Increment(ref nr); var w = new TaskCompletionSource<string>(); wacht[id] = w; post(new { t = "vraag", id = id, wie = wie, ip = ip, d = d }); bool ok = await Task.WhenAny(w.Task, Task.Delay(12000)) == w.Task; TaskCompletionSource<string> weg; wacht.TryRemove(id, out weg);
        await Terug(s, ok ? 200 : 504, "application/json; charset=utf-8", ok ? w.Task.Result : "{\"fout\":\"Afterglow geeft geen antwoord.\"}");
    }
    static bool Gelijk(string a, string b) { if (a.Length != b.Length) return false; int v = 0; for (int i = 0; i < a.Length; i++) v |= a[i] ^ b[i]; return v == 0; }
    static async Task Terug(NetworkStream s, int code, string type, string tekst) {
        var b = Encoding.UTF8.GetBytes(tekst); var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + (code == 200 ? " OK" : " Nee") + "\r\nContent-Type: " + type + "\r\nContent-Length: " + b.Length + "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nX-Frame-Options: DENY\r\nContent-Security-Policy: default-src 'none'; img-src https: data:; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'\r\nConnection: close\r\n\r\n");
        await s.WriteAsync(h, 0, h.Length); await s.WriteAsync(b, 0, b.Length); await s.FlushAsync();
    }
}
