// Luistert mee met wat er uit de luidsprekers komt (WASAPI loopback) en geeft dertig keer per seconde drie getallen door:
// laag, midden en hoog. Er wordt niets opgenomen of bewaard.
using System;
using System.Runtime.InteropServices;
using System.Threading;

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr list); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d); }
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int a, out IntPtr s); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); }
[ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioClient {
    [PreserveSig] int Initialize(int mode, int flags, long dur, long per, IntPtr fmt, IntPtr sess); [PreserveSig] int GetBufferSize(out uint n); [PreserveSig] int GetStreamLatency(out long l); [PreserveSig] int GetCurrentPadding(out uint n);
    [PreserveSig] int IsFormatSupported(int mode, IntPtr f, out IntPtr c); [PreserveSig] int GetMixFormat(out IntPtr f); [PreserveSig] int GetDevicePeriod(out long a, out long b); [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset();
    [PreserveSig] int SetEventHandle(IntPtr h); [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
}
[ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioCaptureClient { [PreserveSig] int GetBuffer(out IntPtr p, out uint n, out uint flags, out long pos, out long qpc); [PreserveSig] int ReleaseBuffer(uint n); [PreserveSig] int GetNextPacketSize(out uint n); }

class Geluid {
    readonly Action<double, double, double> meld; volatile bool aan; Thread draad; readonly object slot = new object();
    public Geluid(Action<double, double, double> meld) { this.meld = meld; }
    public void Zet(bool on) { lock (slot) { aan = on; if (on && (draad == null || !draad.IsAlive)) { draad = new Thread(Loop) { IsBackground = true, Name = "Geluid" }; draad.SetApartmentState(ApartmentState.MTA); draad.Start(); } } }

    void Loop() { while (aan) { try { Luister(); } catch { } if (aan) Thread.Sleep(2000); } } // andere luidspreker gekozen: opnieuw beginnen
    static void Goed(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }

    void Luister() {
        var en = (IMMDeviceEnumerator)new MMDeviceEnumerator(); IMMDevice dev; Goed(en.GetDefaultAudioEndpoint(0, 1, out dev)); string id; dev.GetId(out id);
        var iid = typeof(IAudioClient).GUID; object o; Goed(dev.Activate(ref iid, 23, IntPtr.Zero, out o)); var c = (IAudioClient)o; IntPtr f; Goed(c.GetMixFormat(out f));
        int kan = Marshal.ReadInt16(f, 2), hz = Marshal.ReadInt32(f, 4), blok = Marshal.ReadInt16(f, 12), bits = Marshal.ReadInt16(f, 14), tag = (ushort)Marshal.ReadInt16(f, 0); bool zweef = tag == 3 || (tag == 0xFFFE && Marshal.ReadInt32(f, 24) == 3);
        try {
            if (!zweef || bits != 32) throw new NotSupportedException(); Goed(c.Initialize(0, 0x00020000, 2000000, 0, f, IntPtr.Zero)); var i2 = typeof(IAudioCaptureClient).GUID; object o2; Goed(c.GetService(ref i2, out o2)); var cap = (IAudioCaptureClient)o2; Goed(c.Start());
            double a1 = 1 - Math.Exp(-2 * Math.PI * 150 / hz), a2 = 1 - Math.Exp(-2 * Math.PI * 2200 / hz), l1 = 0, l2 = 0, sb = 0, sm = 0, sh = 0; int n = 0, stil = 0, tel = 0, per = hz / 30; var buf = new float[0]; double pb = .02, pm = .02, ph = .01;
            while (aan) {
                uint vol; Goed(cap.GetNextPacketSize(out vol)); if (vol == 0) { Thread.Sleep(8); if (++stil == 30) meld(0, 0, 0); if (++tel > 250) { tel = 0; IMMDevice d2; string id2 = null; if (en.GetDefaultAudioEndpoint(0, 1, out d2) >= 0) { d2.GetId(out id2); Marshal.ReleaseComObject(d2); } if (id2 != id) break; } continue; }
                stil = 0; IntPtr p; uint fr, vl; long x, y; Goed(cap.GetBuffer(out p, out fr, out vl, out x, out y)); int len = (int)fr * kan; if (buf.Length < len) buf = new float[len]; if ((vl & 2) == 0) Marshal.Copy(p, buf, 0, len); else Array.Clear(buf, 0, len); Goed(cap.ReleaseBuffer(fr));
                for (int i = 0; i < fr; i++) {
                    double s = kan > 1 ? (buf[i * kan] + buf[i * kan + 1]) * .5 : buf[i * kan]; l1 += a1 * (s - l1); l2 += a2 * (s - l2); double m = l2 - l1, h = s - l2; sb += l1 * l1; sm += m * m; sh += h * h;
                    if (++n >= per) { double b = Math.Sqrt(sb / n), mi = Math.Sqrt(sm / n), ho = Math.Sqrt(sh / n); pb = Math.Max(Math.Max(b, pb * .997), .004); pm = Math.Max(Math.Max(mi, pm * .997), .004); ph = Math.Max(Math.Max(ho, ph * .997), .002); // naar de hardste klap van net, zodat zacht ook beweegt
                        meld(Math.Round(b / pb, 3), Math.Round(mi / pm, 3), Math.Round(ho / ph, 3)); sb = sm = sh = 0; n = 0; }
                }
            }
            c.Stop();
        } finally { Marshal.FreeCoTaskMem(f); Marshal.ReleaseComObject(c); Marshal.ReleaseComObject(dev); Marshal.ReleaseComObject(en); }
    }
}
