// Laat in Discord zien wat je draait. Praat met de Discord-app op deze pc via een named pipe, niet via internet.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

class Discord {
    readonly JavaScriptSerializer json = new JavaScriptSerializer(); readonly object slot = new object(); readonly Action<object> post;
    NamedPipeClientStream pijp; string id = "", nieuw; bool aan, bezig; readonly AutoResetEvent wek = new AutoResetEvent(false); string stand = "";
    public Discord(Action<object> post) { this.post = post; }

    public void Zet(Dictionary<string, object> m) {
        lock (slot) {
            aan = m.ContainsKey("on") && (bool)m["on"]; var app = m.ContainsKey("app") ? m["app"] as string ?? "" : ""; if (!System.Text.RegularExpressions.Regex.IsMatch(app, @"^\d{15,22}$")) aan = false;
            if (app != id) { id = app; Dicht(); } object a; m.TryGetValue("wat", out a); nieuw = json.Serialize(a);
            if (!bezig && aan) { bezig = true; new Thread(Loop) { IsBackground = true, Name = "Discord" }.Start(); }
        } wek.Set();
    }
    public void Stop() { lock (slot) aan = false; Dicht(); wek.Set(); }
    void Dicht() { var p = pijp; pijp = null; if (p != null) try { p.Dispose(); } catch { } }
    void Meld(string s) { if (s == stand) return; stand = s; post(new { t = "discord", stand = s }); }

    void Loop() {
        string laatst = null;
        while (true) {
            string wat; lock (slot) { if (!aan) { bezig = false; break; } wat = nieuw; }
            try {
                if (pijp == null) { laatst = null; Verbind(); }
                if (wat != laatst) { // Discord neemt hoogstens vijf wijzigingen per twintig seconden aan
                    Stuur(1, "{\"cmd\":\"SET_ACTIVITY\",\"nonce\":\"" + Guid.NewGuid() + "\",\"args\":{\"pid\":" + System.Diagnostics.Process.GetCurrentProcess().Id + ",\"activity\":" + wat + "}}"); Lees(); laatst = wat; Meld("aan"); wek.WaitOne(4000); }
                else wek.WaitOne(15000);
            } catch (Exception e) { Dicht(); Meld(e is InvalidDataException ? "id" : "weg"); wek.WaitOne(20000); }
        }
        Dicht(); Meld("uit");
    }
    void Verbind() {
        for (int i = 0; i < 10; i++) {
            var p = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.Asynchronous);
            try { p.Connect(300); } catch { p.Dispose(); continue; }
            pijp = p; Stuur(0, "{\"v\":1,\"client_id\":\"" + id + "\"}"); var r = Lees(); if (r.IndexOf("\"READY\"", StringComparison.Ordinal) < 0) throw new InvalidDataException(r); return;
        }
        throw new IOException("Discord staat niet aan");
    }
    void Stuur(int op, string s) { var p = pijp; if (p == null) throw new IOException(); var b = Encoding.UTF8.GetBytes(s); var f = new byte[8 + b.Length]; BitConverter.GetBytes(op).CopyTo(f, 0); BitConverter.GetBytes(b.Length).CopyTo(f, 4); b.CopyTo(f, 8); p.Write(f, 0, f.Length); p.Flush(); }
    string Lees() { var h = Precies(8); int op = BitConverter.ToInt32(h, 0), n = BitConverter.ToInt32(h, 4); if (n < 0 || n > 1 << 20) throw new IOException(); var s = Encoding.UTF8.GetString(Precies(n)); if (op == 2) throw new InvalidDataException(s); return s; }
    byte[] Precies(int n) { // nooit eeuwig wachten op een antwoord
        var b = new byte[n]; int k = 0; while (k < n) { var p = pijp; if (p == null) throw new IOException(); var t = p.ReadAsync(b, k, n - k); if (!t.Wait(6000)) throw new IOException("geen antwoord"); if (t.Result == 0) throw new IOException("dicht"); k += t.Result; } return b;
    }
}
