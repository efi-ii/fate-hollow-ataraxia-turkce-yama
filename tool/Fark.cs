// fark.exe <cerceveliSayfa> <duzZemin> <cikti>: ayni zemine basilmis yari saydam cerceveyi zeminden ayirip saydam resim yapar (genis ekran menuleri icin)
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
static class Fark {
  static byte[] Oku(string f, out int w, out int h) { using (var b = new Bitmap(f)) { w = b.Width; h = b.Height; var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); var p = new byte[w * h * 4]; Marshal.Copy(d.Scan0, p, 0, p.Length); b.UnlockBits(d); return p; } }
  static int Main(string[] a) {
    int w, h, w2, h2; var p = Oku(a[0], out w, out h); var c = Oku(a[1], out w2, out h2); if (w != w2 || h != h2) { Console.WriteLine("boy farkli"); return 1; } int n = w * h;
    var al = new float[n];
    for (int i = 0; i < n; i++) { float m = 0; int enb = 0; for (int k = 0; k < 3; k++) { float P = p[i * 4 + k], C = c[i * 4 + k]; enb = Math.Max(enb, (int)Math.Abs(P - C)); m = Math.Max(m, P > C ? (P - C) / (255 - C) : C > 0 ? (C - P) / C : 0); } al[i] = enb < 5 ? 0 : m; }
    // cevredeki en buyuk saydamsizligi yumusatarak al: zemin deseni cercevede iz birakmasin
    int R = 6; var t = new float[n]; var u = new float[n];
    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float m = 0; for (int q = Math.Max(0, x - R); q <= Math.Min(w - 1, x + R); q++) m = Math.Max(m, al[y * w + q]); t[y * w + x] = m; }
    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float m = 0; for (int q = Math.Max(0, y - R); q <= Math.Min(h - 1, y + R); q++) m = Math.Max(m, t[q * w + x]); u[y * w + x] = m; }
    var o = new byte[n * 4];
    for (int i = 0; i < n; i++) { float s = al[i] == 0 ? 0 : a.Length > 3 ? Math.Max(al[i], u[i]) : al[i]; if (s <= 0) continue; s = Math.Min(1, s); o[i * 4 + 3] = (byte)Math.Round(s * 255); s = o[i * 4 + 3] / 255f; if (s == 0) continue; for (int k = 0; k < 3; k++) o[i * 4 + k] = (byte)Math.Max(0, Math.Min(255, Math.Round((p[i * 4 + k] - c[i * 4 + k] * (1 - s)) / s))); }
    using (var b = new Bitmap(w, h, PixelFormat.Format32bppArgb)) { var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); Marshal.Copy(o, 0, d.Scan0, o.Length); b.UnlockBits(d); b.Save(a[2], ImageFormat.Png); }
    return 0; } }
