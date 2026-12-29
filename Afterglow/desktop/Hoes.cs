// Leest met de tekstherkenner van Windows waar er letters op een hoes staan. Alles gebeurt op deze pc.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.IO; using System.Net; using System.Text.RegularExpressions; using System.Threading.Tasks;
using Windows.Media.Ocr;

static class Hoes {
    static readonly Regex Mag = new Regex(@"^https://[a-z0-9\-]+\.(scdn\.co|spotifycdn\.com|dzcdn\.net)/[\w\-./]+$"); // alleen hoezen van Spotify en Deezer
    static List<OcrEngine> talen;
    static List<OcrEngine> Talen() {
        if (talen != null) return talen; talen = new List<OcrEngine>();
        foreach (var t in OcrEngine.AvailableRecognizerLanguages) { if (talen.Count == 2) break; var e = OcrEngine.TryCreateFromLanguage(t); if (e != null) talen.Add(e); }
        return talen;
    }
    // Een antwoord per woord: tekst, regel, en plek als deel van de hoes (0 tot 1).
    public static async void Vraag(Dictionary<string, object> m, Action<object> post) {
        object uit = null; string url = m["url"] as string ?? "";
        try { if (Mag.IsMatch(url)) using (var w = new WebClient()) { var raw = await w.DownloadDataTaskAsync(url); uit = await Task.Run(() => Lees(raw)); } } catch { }
        post(new { t = "hoes", id = m["id"], w = uit });
    }
    public static async Task<List<object>> Lees(byte[] raw) {
        if (Talen().Count == 0) return null; var o = new List<object>(); int regel = 0;
        using (var ms = new MemoryStream(raw)) using (var src = new Bitmap(ms))
            for (int pas = 0; pas < 5; pas++) { // gewoon, zwart-wit met meer contrast, klein (grote letters), en een kwartslag naar beide kanten
                int N = pas == 2 ? 420 : 1200, draai = pas == 3 ? 90 : pas == 4 ? 270 : 0;
                using (var b = Maak(src, N, pas == 1, draai)) using (var sb = await Zacht(b))
                    for (int e = 0; e < (pas < 2 ? talen.Count : 1); e++) {
                        var r = await Klaar(talen[e].RecognizeAsync(sb));
                        foreach (var l in r.Lines) { regel++; foreach (var w in l.Words) {
                            double x = w.BoundingRect.X / N, y = w.BoundingRect.Y / N, bw = w.BoundingRect.Width / N, bh = w.BoundingRect.Height / N;
                            if (draai == 90) { var t = x; x = y; y = 1 - t - bw; t = bw; bw = bh; bh = t; } else if (draai == 270) { var t = y; y = x; x = 1 - t - bh; t = bw; bw = bh; bh = t; }
                            o.Add(new { s = w.Text, r = regel, d = draai, x = Math.Round(x, 4), y = Math.Round(y, 4), b = Math.Round(bw, 4), h = Math.Round(bh, 4) }); } }
                    }
            }
        return o;
    }
    static Bitmap Maak(Bitmap s, int N, bool grijs, int draai) {
        var b = new Bitmap(N, N, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(b)) using (var a = new ImageAttributes()) {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (grijs) a.SetColorMatrix(new ColorMatrix(new[] { new[] { .54f, .54f, .54f, 0, 0 }, new[] { 1.06f, 1.06f, 1.06f, 0, 0 }, new[] { .2f, .2f, .2f, 0, 0 }, new[] { 0f, 0, 0, 1, 0 }, new[] { -.4f, -.4f, -.4f, 0, 1 } }));
            g.DrawImage(s, new Rectangle(0, 0, N, N), 0, 0, s.Width, s.Height, GraphicsUnit.Pixel, a);
        }
        if (draai == 90) b.RotateFlip(RotateFlipType.Rotate90FlipNone); else if (draai == 270) b.RotateFlip(RotateFlipType.Rotate270FlipNone); return b;
    }
    static async Task<Windows.Graphics.Imaging.SoftwareBitmap> Zacht(Bitmap b) {
        using (var ms = new MemoryStream()) { b.Save(ms, ImageFormat.Bmp);
            using (var ras = new Windows.Storage.Streams.InMemoryRandomAccessStream()) using (var dw = new Windows.Storage.Streams.DataWriter(ras)) {
                dw.WriteBytes(ms.ToArray()); await Klaar(dw.StoreAsync()); dw.DetachStream(); ras.Seek(0);
                var dec = await Klaar(Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(ras));
                return await Klaar(dec.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied)); } }
    }
    static Task<T> Klaar<T>(Windows.Foundation.IAsyncOperation<T> op) { return WindowsRuntimeSystemExtensions.AsTask(op); }
}
