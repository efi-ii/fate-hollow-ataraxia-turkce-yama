// HD Turkce gorsellerden, oyunun orijinal kucuk (SD) boyutunda gorsel uretir. Android (Kirikiroid2) ve HD olmayan surum SD kullanir.
// sduret.exe <hdKlasoru> <ciktiKlasoru> <orijinalKlasor> [orijinalKlasor...]   (ilk bulunan klasordeki boyut ve uzanti gecerlidir)
// Motor her adin once .tlg'sine baktigi icin orijinali .tlg olan gorsel yine .tlg (TLG5, kayipsiz) yazilir.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text;
static class SdUret {
  class Orj { public string Yol, Uz; public Size Boy; }
  static bool Tlg0(byte[] b) { return b[0] == 'T' && b[3] == '0'; }
  static Size Boyut(string f) {
    var b = new byte[64]; using (var s = File.OpenRead(f)) s.Read(b, 0, 64);
    if (b[0] == 0x89) return new Size(b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19], b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23]);
    if (b[0] == 'B' && b[1] == 'M') return new Size(BitConverter.ToInt32(b, 18), Math.Abs(BitConverter.ToInt32(b, 22)));
    int o = Tlg0(b) ? 15 : 0; if (b[o] != 'T' || b[o + 1] != 'L' || b[o + 2] != 'G') return Size.Empty;
    int p = o + 11 + (b[o + 3] == '6' ? 4 : 1); return new Size(BitConverter.ToInt32(b, p), BitConverter.ToInt32(b, p + 4));
  }
  static byte[] Ham(Bitmap b) { var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); var p = new byte[b.Width * b.Height * 4]; Marshal.Copy(d.Scan0, p, 0, p.Length); b.UnlockBits(d); return p; }
  static byte[] Tlg5(byte[] px, int w, int h) {
    const int B = 4; var m = new MemoryStream(); var o = new BinaryWriter(m); o.Write(Encoding.ASCII.GetBytes("TLG5.0\0raw\x1a")); o.Write((byte)4); o.Write(w); o.Write(h); o.Write(B);
    int n = (h - 1) / B + 1; for (int i = 0; i < n; i++) o.Write(4 * (5 + w * Math.Min(B, h - i * B)));
    var t = new byte[4][]; var on = new byte[4]; var d = new byte[4];
    for (int i = 0; i < n; i++) { int s = Math.Min(B, h - i * B); for (int c = 0; c < 4; c++) t[c] = new byte[w * s];
      for (int y = 0; y < s; y++) { Array.Clear(on, 0, 4); int r = (i * B + y) * w * 4;
        for (int x = 0; x < w; x++) { for (int c = 0; c < 4; c++) { int q = r + x * 4 + c; byte v = (byte)(px[q] - (q >= w * 4 ? px[q - w * 4] : 0)); d[c] = (byte)(v - on[c]); on[c] = v; }
          int k = y * w + x; t[0][k] = (byte)(d[0] - d[1]); t[1][k] = d[1]; t[2][k] = (byte)(d[2] - d[1]); t[3][k] = d[3]; } }
      for (int c = 0; c < 4; c++) { o.Write((byte)1); o.Write(t[c].Length); o.Write(t[c]); } } // 1 = sikistirilmamis; xp3 zaten sikistirir
    return m.ToArray(); }
  // Orijinal TLG0 sarmalayicisindaki etiketler (konum bilgisi vb.) korunur
  static byte[] Sar(byte[] ham, string orj) { var b = File.ReadAllBytes(orj); if (!Tlg0(b)) return ham; int son = 15 + BitConverter.ToInt32(b, 11); if (son >= b.Length) return ham;
    var m = new MemoryStream(); m.Write(b, 0, 11); m.Write(BitConverter.GetBytes(ham.Length), 0, 4); m.Write(ham, 0, ham.Length); m.Write(b, son, b.Length - son); return m.ToArray(); }
  static int Main(string[] a) {
    Directory.CreateDirectory(a[1]); var boy = new Dictionary<string, Orj>(StringComparer.InvariantCultureIgnoreCase);
    foreach (var k in a.Skip(2)) foreach (var f in Directory.GetFiles(k, "*", SearchOption.AllDirectories).OrderBy(x => x.EndsWith(".tlg", StringComparison.OrdinalIgnoreCase) ? 0 : 1)) {
      var ad = Path.GetFileNameWithoutExtension(f); if (boy.ContainsKey(ad)) continue; var s = Boyut(f); if (!s.IsEmpty) boy[ad] = new Orj { Yol = f, Uz = Path.GetExtension(f).ToLowerInvariant(), Boy = s }; }
    var say = new SortedDictionary<string, int>(); int etiket = 0;
    foreach (var f in Directory.GetFiles(a[0], "*.png")) {
      var ad = Path.GetFileNameWithoutExtension(f); Orj j; if (!boy.TryGetValue(ad, out j)) { Console.WriteLine("orijinal yok: " + ad); continue; } var s = j.Boy;
      using (var h = new Bitmap(f)) {
        if (Math.Abs(h.Width / 2.0 - s.Width) > 1 || Math.Abs(h.Height / 2.0 - s.Height) > 1) s = new Size((h.Width + 1) / 2, (h.Height + 1) / 2); // HD duzeni SD'den farkliysa HD'nin yarisi
        using (var r = new Bitmap(s.Width, s.Height, PixelFormat.Format32bppPArgb)) {
          using (var g = Graphics.FromImage(r)) using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.CompositingMode = CompositingMode.SourceCopy; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(h, new Rectangle(0, 0, s.Width, s.Height), 0, 0, h.Width, h.Height, GraphicsUnit.Pixel, ia); }
          using (var d = r.Clone(new Rectangle(0, 0, s.Width, s.Height), PixelFormat.Format32bppArgb)) {
            string c = Path.Combine(a[1], Path.GetFileNameWithoutExtension(f) + j.Uz); int n; say.TryGetValue(j.Uz, out n); say[j.Uz] = n + 1;
            if (j.Uz == ".tlg") { var ham = Tlg5(Ham(d), s.Width, s.Height); var sar = Sar(ham, j.Yol); if (sar != ham) etiket++; File.WriteAllBytes(c, sar); }
            else d.Save(c, j.Uz == ".bmp" ? ImageFormat.Bmp : ImageFormat.Png); } } } }
    foreach (var k in say) Console.WriteLine(k.Key + " " + k.Value); Console.WriteLine("etiketli " + etiket); return 0; }
}
