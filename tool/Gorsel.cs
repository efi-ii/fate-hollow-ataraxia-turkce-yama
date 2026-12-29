// Gorsellere yazi cizer.  gorsel.exe <is.json> <hdKlasoru> <enKlasoru> <ciktiKlasoru> [ad filtresi]
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging;
using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Web.Script.Serialization; using System.Drawing.Text;
using D = System.Collections.Generic.Dictionary<string, object>;
static class Gorsel {
  [DllImport("gdi32", CharSet = CharSet.Unicode)] static extern uint GetGlyphIndicesW(IntPtr h, string s, int c, ushort[] g, uint f);
  [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr h, IntPtr o);
  [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr h);
  static string hd, en;
  static float F(object o) { return Convert.ToSingle(o, System.Globalization.CultureInfo.InvariantCulture); }
  static object Al(D d, string k, object v) { object o; return d.TryGetValue(k, out o) && o != null ? o : v; }
  static object[] Dizi(object o) { var a = o as System.Collections.ArrayList; return a != null ? a.ToArray() : (object[])o; }
  static Color Renk(object o) { var s = ((string)o).TrimStart('#'); int a = 255; if (s.Length == 8) { a = Convert.ToInt32(s.Substring(6), 16); s = s.Substring(0, 6); } if (s.Length != 6) throw new Exception("renk #RRGGBB ya da #RRGGBBAA olmali: " + o); return Color.FromArgb(a, Color.FromArgb(Convert.ToInt32(s, 16))); }
  static RectangleF Kutu(object o) { var a = Dizi(o); return new RectangleF(F(a[0]), F(a[1]), F(a[2]), F(a[3])); }
  static Bitmap Ac(string yol) { using (var b = new Bitmap(yol)) { var r = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb); using (var g = Graphics.FromImage(r)) { g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(b, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel); } return r; } }
  static Bitmap Buyut(Bitmap b, int w, int h) { var r = new Bitmap(w, h, PixelFormat.Format32bppArgb); using (var g = Graphics.FromImage(r)) using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(b, new Rectangle(0, 0, w, h), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, ia); } return r; }
  static Bitmap Kaynak(string k, string ad) {
    if (k == "hd") return Ac(Path.Combine(hd, ad + ".png"));
    if (k == "en") { using (var b = Ac(Path.Combine(en, ad + ".png"))) return Buyut(b, b.Width * 2, b.Height * 2); }
    if (k.StartsWith("hd:")) return Ac(Path.Combine(hd, k.Substring(3) + ".png"));
    if (k.StartsWith("en:")) return Kaynak("en", k.Substring(3));
    throw new Exception("kaynak: " + k);
  }
  static byte[] Oku(Bitmap b) { var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); var p = new byte[b.Width * b.Height * 4]; Marshal.Copy(d.Scan0, p, 0, p.Length); b.UnlockBits(d); return p; }
  static void Yaz(Bitmap b, byte[] p) { var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); Marshal.Copy(p, 0, d.Scan0, p.Length); b.UnlockBits(d); }
  // Kutunun icini kenarindaki piksellerden gecisle doldurur (duz ya da gecisli zeminde yazi silmek icin)
  static void Sil(Bitmap b, Rectangle k, string yon) {
    k.Intersect(new Rectangle(0, 0, b.Width, b.Height)); var p = Oku(b); var q = (byte[])p.Clone(); int w = b.Width;
    int x0 = Math.Max(0, k.Left - 1), x1 = Math.Min(b.Width - 1, k.Right), y0 = Math.Max(0, k.Top - 1), y1 = Math.Min(b.Height - 1, k.Bottom);
    for (int y = k.Top; y < k.Bottom; y++) for (int x = k.Left; x < k.Right; x++) for (int c = 0; c < 4; c++) {
      float tx = (x - x0) / (float)Math.Max(1, x1 - x0), ty = (y - y0) / (float)Math.Max(1, y1 - y0);
      float h = p[(y * w + x0) * 4 + c] * (1 - tx) + p[(y * w + x1) * 4 + c] * tx, v = p[(y0 * w + x) * 4 + c] * (1 - ty) + p[(y1 * w + x) * 4 + c] * ty;
      float s = yon == "yatay" ? h : yon == "dikey" ? v : (h + v) / 2; q[(y * w + x) * 4 + c] = (byte)Math.Max(0, Math.Min(255, s + 0.5f)); }
    Yaz(b, q);
  }
  static void Bulan(Bitmap b, float r) { if (r < 0.5f) return; int w = b.Width, h = b.Height; var p = Oku(b); var a = new float[w * h]; for (int i = 0; i < a.Length; i++) a[i] = p[i * 4 + 3]; int n = Math.Max(1, (int)Math.Round(r / 1.7)); var t = new float[w * h];
    for (int tur = 0; tur < 3; tur++) { for (int y = 0; y < h; y++) { float s = 0; for (int x = -n; x < w; x++) { if (x + n < w) s += a[y * w + x + n]; if (x - n - 1 >= 0) s -= a[y * w + x - n - 1]; if (x >= 0) t[y * w + x] = s / (2 * n + 1); } }
      for (int x = 0; x < w; x++) { float s = 0; for (int y = -n; y < h; y++) { if (y + n < h) s += t[(y + n) * w + x]; if (y - n - 1 >= 0) s -= t[(y - n - 1) * w + x]; if (y >= 0) a[y * w + x] = s / (2 * n + 1); } } }
    for (int i = 0; i < a.Length; i++) p[i * 4 + 3] = (byte)Math.Max(0, Math.Min(255, a[i] + 0.5f)); Yaz(b, p); }
  static void Guclendir(Bitmap b, float k, Color c) { var p = Oku(b); for (int i = 0; i < p.Length; i += 4) { p[i] = c.B; p[i + 1] = c.G; p[i + 2] = c.R; p[i + 3] = (byte)Math.Min(255, p[i + 3] * k); } Yaz(b, p); }
  [DllImport("gdi32")] static extern bool DeleteObject(IntPtr h);
  [DllImport("gdi32")] static extern bool DeleteDC(IntPtr h);
  static readonly Dictionary<string, bool> varMi = new Dictionary<string, bool>();
  static bool Var(FontFamily f, FontStyle st, char c) { var an = f.Name + "|" + (int)st + "|" + c; bool s; if (varMi.TryGetValue(an, out s)) return s; var dc = CreateCompatibleDC(IntPtr.Zero); using (var fo = new Font(f, 20, st)) { var hf = fo.ToHfont(); var eski = SelectObject(dc, hf); var g = new ushort[1]; GetGlyphIndicesW(dc, c.ToString(), 1, g, 1); SelectObject(dc, eski); DeleteObject(hf); DeleteDC(dc); return varMi[an] = g[0] != 0xffff; } }
  static GraphicsPath Ham(FontFamily f, FontStyle st, string s) { var p = new GraphicsPath(FillMode.Winding); p.AddString(s, f, (int)st, 1000, PointF.Empty, StringFormat.GenericTypographic); return p; }
  static List<GraphicsPath> Parcala(GraphicsPath p) { var l = new List<GraphicsPath>(); if (p.PointCount == 0) return l; using (var it = new GraphicsPathIterator(p)) { bool kap; for (; ; ) { var q = new GraphicsPath(FillMode.Winding); if (it.NextSubpath(q, out kap) == 0) break; l.Add(q); } } return l; }
  // Fontta olmayan Turkce harfleri fontun kendi parcalarindan kurar
  static GraphicsPath Harf(FontFamily f, FontStyle st, char c) {
    if (c == ' ' || "ğĞşŞıİ".IndexOf(c) < 0 || Var(f, st, c)) return Ham(f, st, c.ToString());
    if (c == 'ı') { var ps = Parcala(Ham(f, st, "i")).OrderBy(x => x.GetBounds().Top).ToList(); var r = new GraphicsPath(FillMode.Winding); foreach (var q in ps.Skip(ps.Count > 1 ? 1 : 0)) r.AddPath(q, false); return r; }
    char tb = c == 'ğ' ? 'g' : c == 'Ğ' ? 'G' : c == 'ş' ? 's' : c == 'Ş' ? 'S' : 'I'; var t = Ham(f, st, tb.ToString()); var tk = t.GetBounds(); float ox = tk.X + tk.Width / 2;
    if (c == 'İ') { var n = Parcala(Ham(f, st, "i")).OrderBy(x => x.GetBounds().Top).First(); var nk = n.GetBounds(); using (var m = new Matrix()) { m.Translate(ox - nk.X - nk.Width / 2, tk.Top - nk.Height * 1.25f - nk.Top); n.Transform(m); } t.AddPath(n, false); return t; }
    if (c == 'ş' || c == 'Ş') { string kk = c == 'ş' ? "c" : "C", kc = c == 'ş' ? "ç" : "Ç"; var c0 = Ham(f, st, kk).GetBounds(); var cc = Ham(f, st, kc); var pc = Parcala(cc); GraphicsPath sed = null; foreach (var q in pc) if (q.GetBounds().Top > c0.Bottom - c0.Height * 0.25f) sed = q;
      if (sed == null) { sed = new GraphicsPath(FillMode.Winding); sed.AddString(Var(f, st, '¸') ? "¸" : ",", f, (int)st, 1000, PointF.Empty, StringFormat.GenericTypographic); }
      var sk = sed.GetBounds(); using (var m = new Matrix()) { m.Translate(ox - sk.X - sk.Width / 2, tk.Bottom - tk.Height * 0.02f - sk.Top); sed.Transform(m); } t.AddPath(sed, false); return t; }
    { var ik = Ham(f, st, "l").GetBounds(); float kal = Math.Max(45, Math.Min(ik.Width, 190) * 0.62f), gen = tk.Width * (c == 'ğ' ? 0.52f : 0.42f), yuk = gen * 0.42f, alt = tk.Top - tk.Height * 0.07f - kal / 2; // kavisli isaret
      var b = new GraphicsPath(FillMode.Winding); b.AddArc(ox - gen / 2, alt - yuk * 2, gen, yuk * 2, 0, 180); using (var pn = new Pen(Color.Black, kal) { StartCap = LineCap.Round, EndCap = LineCap.Round }) b.Widen(pn); t.AddPath(b, false); return t; }
  }
  static float Ilerle(Graphics g, Font fo, FontFamily f, FontStyle st, char c) { char k = c; if (!Var(f, st, c)) { int i = "ğĞşŞıİ".IndexOf(c); if (i >= 0) k = "gGsSiI"[i]; } using (var sf = new StringFormat(StringFormat.GenericTypographic)) { sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces; return g.MeasureString(k.ToString(), fo, 100000, sf).Width; } }
  static GraphicsPath Metin(string metin, FontFamily f, FontStyle st, bool dikey, float ara, float satir, string hiza, float buyukOran) {
    var r = new GraphicsPath(FillMode.Winding); float em = f.GetEmHeight(st), asc = f.GetCellAscent(st) * 1000f / em; var sat = metin.Split('\n');
    using (var bm = new Bitmap(1, 1)) using (var g = Graphics.FromImage(bm)) using (var fo = new Font(f, 1000, st, GraphicsUnit.Pixel)) { g.TextRenderingHint = TextRenderingHint.AntiAlias;
      if (dikey) { float kap = Ham(f, st, "H").GetBounds().Height; float sx = 0; for (int s = sat.Length - 1; s >= 0; s--) { float y = 0; foreach (char c in sat[s]) { if (c == ' ') { y += kap * 0.55f; continue; } using (var h = Harf(f, st, c)) using (var m = new Matrix()) { var k = h.GetBounds(); bool kucuk = false; m.Translate(sx - k.X - k.Width / 2, y - (kucuk ? 0 : k.Y)); h.Transform(m); r.AddPath(h, false); y += k.Height + kap * 0.16f + ara * 1000; } } sx += 1000 * satir; } return r; }
      var gen = sat.Select(s => s.Sum(c => Ilerle(g, fo, f, st, c) + ara * 1000) - ara * 1000).ToArray(); float enb = gen.Max();
      for (int s = 0; s < sat.Length; s++) { float x = hiza == "sol" ? 0 : hiza == "sag" ? enb - gen[s] : (enb - gen[s]) / 2; bool bas = true;
        foreach (char c in sat[s]) { using (var h = Harf(f, st, c)) using (var m = new Matrix()) { m.Translate(x, s * 1000 * satir); if (buyukOran > 0 && !bas) { } h.Transform(m); if (h.PointCount > 0) r.AddPath(h, false); } x += Ilerle(g, fo, f, st, c) + ara * 1000; bas = c == ' '; } } }
    return r; }
  static Brush Firca(object d, RectangleF k) { if (d is string) return new SolidBrush(Renk(d)); var a = Dizi(d); k.Inflate(1, 1); var b = new LinearGradientBrush(k, Color.Black, Color.White, LinearGradientMode.Vertical); var cb = new ColorBlend(a.Length); for (int i = 0; i < a.Length; i++) { cb.Colors[i] = Renk(a[i]); cb.Positions[i] = i / (float)(a.Length - 1); } b.InterpolationColors = cb; b.WrapMode = WrapMode.TileFlipXY; return b; }
  static void Yazi(Bitmap b, D o, string ad) {
    string fn = (string)Al(o, "font", "MS Gothic"); FontFamily f; try { f = new FontFamily(fn); } catch { throw new Exception("font yok: " + fn); }
    var st = FontStyle.Regular; if ((bool)Al(o, "kalin", false)) st |= FontStyle.Bold; if ((bool)Al(o, "italik", false)) st |= FontStyle.Italic; if (!f.IsStyleAvailable(st)) st = f.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold;
    var k = Kutu(o["kutu"]); string hiza = (string)Al(o, "hiza", "orta"), dh = (string)Al(o, "dikeyHiza", "orta"); bool dikey = (bool)Al(o, "dikey", false); string metin = (string)o["metin"];
    using (var p = Metin(metin, f, st, dikey, F(Al(o, "harfAra", 0)), F(Al(o, "satirAra", 1.15)), hiza, 0)) {
      if (p.PointCount == 0) return; float eg = F(Al(o, "egim", 0)); if (eg != 0) using (var m = new Matrix(1, 0, -eg, 1, 0, 0)) p.Transform(m);
      var pk = p.GetBounds(); float boy = F(Al(o, "boy", 0)); float kap = Ham(f, st, "H").GetBounds().Height; float sy = boy > 0 ? boy / kap : k.Height / pk.Height; float sx = sy;
      float enAz = F(Al(o, "enAzDaralt", 0.78)); if (pk.Height * sy > k.Height + 0.5f) { sy = k.Height / pk.Height; sx = sy; }
      if (pk.Width * sx > k.Width) { float d = k.Width / (pk.Width * sx); if (d < enAz) { sy *= d / enAz; sx = sy; d = enAz; } sx = sy * d; }
      float gercek = kap * sy; if (gercek < 13) Console.WriteLine("UYARI kucuk yazi " + ad + ": buyuk harf " + gercek.ToString("0.0") + "px  \"" + metin.Replace("\n", "|") + "\"");
      // satirlar ayni taban cizgisinde dursun: dikey ortalama buyuk harf yuksekligine gore
      float W = pk.Width * sx, H = pk.Height * sy, tx = hiza == "sol" ? k.X : hiza == "sag" ? k.Right - W : k.X + (k.Width - W) / 2, ty = dh == "ust" ? k.Y : dh == "alt" ? k.Bottom - H : k.Y + (k.Height - H) / 2;
      if (!dikey && metin.IndexOf('\n') < 0 && dh == "orta") { var hk = Ham(f, st, "H").GetBounds(); float hy = k.Y + (k.Height - hk.Height * sy) / 2 - hk.Y * sy; float t2 = hy + pk.Y * sy; if (t2 >= k.Y - 0.5f && t2 + H <= k.Bottom + 0.5f) ty = t2; }
      using (var m = new Matrix()) { m.Translate(tx, ty); m.Scale(sx, sy); m.Translate(-pk.X, -pk.Y); p.Transform(m); }
      float aci = F(Al(o, "aci", 0)); if (aci != 0) using (var m = new Matrix()) { m.RotateAt(aci, new PointF(k.X + k.Width / 2, k.Y + k.Height / 2)); p.Transform(m); }
      var gk = p.GetBounds(); var kon = Dizi(Al(o, "kontur", new object[0])).Cast<D>().ToList(); float enk = kon.Count > 0 ? kon.Max(x => F(x["kalinlik"])) : 0;
      Action<Graphics, Brush, float> ciz = (g, br, kal) => { if (kal > 0) using (var pn = new Pen(br, kal * 2) { LineJoin = LineJoin.Round }) g.DrawPath(pn, p); g.FillPath(br, p); };
      Func<Bitmap> kat = () => new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb);
      Action<Graphics> ayar = g => { g.SmoothingMode = SmoothingMode.HighQuality; g.PixelOffsetMode = PixelOffsetMode.HighQuality; };
      using (var ust = kat()) { using (var gu = Graphics.FromImage(ust)) { ayar(gu);
          object go; if (o.TryGetValue("golge", out go) && go != null) { var gd = (D)go; using (var t = kat()) { using (var g = Graphics.FromImage(t)) { ayar(g); g.TranslateTransform(F(Al(gd, "dx", 2)), F(Al(gd, "dy", 2))); ciz(g, Brushes.Black, enk); } Bulan(t, F(Al(gd, "bulanik", 0))); var c = Renk(gd["renk"]); Guclendir(t, F(Al(gd, "guc", 1)) * c.A / 255f, c); gu.DrawImageUnscaled(t, 0, 0); } }
          object pa; if (o.TryGetValue("parlama", out pa) && pa != null) { var gd = (D)pa; using (var t = kat()) { using (var g = Graphics.FromImage(t)) { ayar(g); ciz(g, Brushes.Black, enk); } Bulan(t, F(gd["yaricap"])); var c = Renk(gd["renk"]); Guclendir(t, F(Al(gd, "guc", 1.6)) * c.A / 255f, c); gu.DrawImageUnscaled(t, 0, 0); } }
          foreach (var x in kon.OrderByDescending(z => F(z["kalinlik"]))) using (var br = Firca(x["renk"], gk)) ciz(gu, br, F(x["kalinlik"])); }
        using (var gu = Graphics.FromImage(ust)) { ayar(gu); using (var br = Firca(Al(o, "dolgu", "#FFFFFF"), gk)) gu.FillPath(br, p); }
        float op = F(Al(o, "opaklik", 1)); using (var g = Graphics.FromImage(b)) using (var ia = new ImageAttributes()) { ia.SetColorMatrix(new ColorMatrix { Matrix33 = op }); g.SetClip(new Rectangle(0, 0, b.Width, b.Height)); g.DrawImage(ust, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, ia); } }
      if (gk.Left - enk < -1 || gk.Top - enk < -1 || gk.Right + enk > b.Width + 1 || gk.Bottom + enk > b.Height + 1) Console.WriteLine("UYARI tasma " + ad + ": \"" + metin.Replace("\n", "|") + "\"");
    } }
  static int Main(string[] a) {
    Console.OutputEncoding = new System.Text.UTF8Encoding(false); hd = a[1]; en = a[2]; var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; int ok = 0, ha = 0; Directory.CreateDirectory(a[3]);
    foreach (var x in Dizi(js.DeserializeObject(File.ReadAllText(a[0])))) { var d = (D)x; var ad = (string)d["ad"]; if (a.Length > 4 && ad.IndexOf(a[4], StringComparison.OrdinalIgnoreCase) < 0) continue; if (d.ContainsKey("atla")) continue;
      try { string tb = (string)Al(d, "taban", "hd"); Bitmap b; var hdYol = Path.Combine(hd, ad + ".png"); var enYol = Path.Combine(en, ad + ".png");
        if (tb == "bos" || tb.StartsWith("#")) { int w, h; object bo; if (d.TryGetValue("boyut", out bo)) { var q = Dizi(bo); w = (int)F(q[0]); h = (int)F(q[1]); } else if (File.Exists(enYol)) using (var e = new Bitmap(enYol)) { w = e.Width * 2; h = e.Height * 2; } else using (var e = new Bitmap(hdYol)) { w = e.Width; h = e.Height; } b = new Bitmap(w, h, PixelFormat.Format32bppArgb); if (tb != "bos") using (var g = Graphics.FromImage(b)) g.Clear(Renk(tb)); }
        else b = Kaynak(tb, ad);
        foreach (var y in Dizi(Al(d, "islem", new object[0]))) { var o = (D)y; var op = (string)o["op"]; int n = (int)F(Al(o, "tekrar", 1)); float dx = F(Al(o, "tekrarDx", 0)), dy = F(Al(o, "tekrarDy", 0));
          for (int i = 0; i < n; i++) { var o2 = new D(o); foreach (var kn in new[] { "kutu", "hedef" }) if (o.ContainsKey(kn)) { var q = Dizi(o[kn]).ToArray(); q[0] = F(q[0]) + dx * i; q[1] = F(q[1]) + dy * i; o2[kn] = q; }
            object du; if (o.TryGetValue("durumlar", out du)) { var ds = Dizi(du); if (i < ds.Length) foreach (var kv in (D)ds[i]) o2[kv.Key] = kv.Value; }
            if (op == "yazi") Yazi(b, o2, ad); else if (op == "sil") Sil(b, Rectangle.Round(Kutu(o2["kutu"])), (string)Al(o, "yon", "iki"));
            else if (op == "temizle" || op == "doldur") { using (var g = Graphics.FromImage(b)) { g.CompositingMode = CompositingMode.SourceCopy; var kk = Kutu(o2["kutu"]); using (var br = op == "temizle" ? new SolidBrush(Color.Transparent) : Firca(o2["renk"], kk)) g.FillRectangle(br, Rectangle.Round(kk)); } }
            else if (op == "kopya") { var kk = Rectangle.Round(Kutu(o2["kaynakKutu"])); var h = Dizi(o2["hedef"]); int hw = h.Length > 2 ? (int)F(h[2]) : kk.Width, hh = h.Length > 3 ? (int)F(h[3]) : kk.Height; using (var s = Al(o, "kaynak", "hd").Equals("bu") ? new Bitmap(b) : Kaynak((string)Al(o, "kaynak", "hd"), ad)) using (var g = Graphics.FromImage(b)) using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.CompositingMode = (bool)Al(o, "karistir", false) ? CompositingMode.SourceOver : CompositingMode.SourceCopy; g.InterpolationMode = hw == kk.Width && hh == kk.Height ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(s, new Rectangle((int)F(h[0]), (int)F(h[1]), hw, hh), kk.X, kk.Y, kk.Width, kk.Height, GraphicsUnit.Pixel, ia); } }
            else if (op == "cokgen" || op == "elips") { using (var t = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb)) { using (var gp = new GraphicsPath()) { if (op == "elips") gp.AddEllipse(Kutu(o2["kutu"])); else gp.AddPolygon(Dizi(o2["noktalar"]).Select(z => { var q = Dizi(z); return new PointF(F(q[0]), F(q[1])); }).ToArray()); float yu = F(Al(o, "yumusak", 0)), ac = F(Al(o, "aci", 0)); if (ac != 0) using (var m = new Matrix()) { var gb = gp.GetBounds(); m.RotateAt(ac, new PointF(gb.X + gb.Width / 2, gb.Y + gb.Height / 2)); gp.Transform(m); } using (var g = Graphics.FromImage(t)) { g.SmoothingMode = SmoothingMode.HighQuality; g.PixelOffsetMode = PixelOffsetMode.HighQuality; using (var br = Firca(o2["renk"], gp.GetBounds())) g.FillPath(br, gp); } if (yu > 0) { Bulan(t, yu); if (o2["renk"] is string) Guclendir(t, 1, Renk(o2["renk"])); } } using (var g = Graphics.FromImage(b)) g.DrawImage(t, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel); } }
            else if (op == "dondur") b.RotateFlip(RotateFlipType.Rotate180FlipNone); else throw new Exception("bilinmeyen op " + op); } }
        b.Save(Path.Combine(a[3], ad + ".png"), ImageFormat.Png); b.Dispose(); ok++; } catch (Exception e) { ha++; Console.WriteLine("HATA " + ad + ": " + e.Message); } }
    Console.WriteLine("cizilen " + ok + ", hata " + ha); return ha > 0 ? 1 : 0; } }
