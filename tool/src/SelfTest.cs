using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace FhaCeviri
{
    /// <summary>
    /// 'fhaceviri test': checks the parsers against every text file of the real source archive.
    ///  1. writing the source text back must reproduce the file exactly
    ///  2. the source text itself must pass validation
    ///  3. a fake Turkish text put into every unit must be read back, with everything around it unchanged
    ///  4. our .mo compiler must agree with the .mo files of the source archive
    /// </summary>
    static class SelfTest
    {
        const string Mark = "ĞÜŞİÖÇ ğüşıöç ";

        public static int Run(Project p)
        {
            var bad = new List<string>();
            int files = 0, units = 0;
            var texts = new List<Tuple<string, string>>();
            using (var x = new Xp3Reader(p.SourceArchive))
            {
                if (x.Filter == null) bad.Add("xp3filter.tjs bulunamadi (sifre cozulemez)");
                int adler = 0;
                foreach (var e in x.Entries)
                {
                    bool ks = e.Name.EndsWith(".ks", StringComparison.OrdinalIgnoreCase);
                    if (!ks && !Project.IsTextFile(e.Name)) continue;
                    byte[] d = x.Read(e);
                    if (Xp3Writer.Adler32(d) != e.Adler) adler++;
                    if (ks || DataText.KindOf(e.Name) != DataKind.None) texts.Add(Tuple.Create(e.Name, TextCodec.Decode(d)));
                }
                if (adler > 0) bad.Add(adler + " dosyada adler ozeti tutmuyor: sifre cozme hatali olabilir");
                foreach (var n in new[] { "Translation", "Settings" }) CheckMo(x, n, bad);
            }
            object gate = new object();
            Parallel.ForEach(texts, t =>
            {
                var b = new List<string>();
                int n = t.Item1.EndsWith(".ks", StringComparison.OrdinalIgnoreCase) ? CheckKs(t.Item1, t.Item2, b) : CheckData(t.Item1, t.Item2, b);
                lock (gate) { files++; units += n; bad.AddRange(b); }
            });
            foreach (var l in bad.Take(40)) Console.WriteLine("HATA  " + l);
            Console.WriteLine(files + " metin dosyasi, " + units + " birim denendi, " + bad.Count + " hata");
            return bad.Count == 0 ? 0 : 3;
        }

        static void Valid(string file, string ctx, string src, string tr, List<string> bad)
        {
            var errs = new List<string>(); string f;
            Project.ValidateEntry(file, ctx, src, tr, errs, new List<string>(), out f);
            foreach (var e in errs) bad.Add(file + " [" + ctx + "] dogrulama: " + e);
            if (f != tr) bad.Add(file + " [" + ctx + "] dogrulama metni degistirdi: " + tr + " => " + f);
        }

        static int CheckKs(string name, string text, List<string> bad)
        {
            var ks = new KsScript(text);
            if (ks.Apply(u => u.Source) != text) bad.Add(name + ": geri yazilan metin ayni degil");
            if (ks.Units.Select(u => u.Context).Distinct().Count() != ks.Units.Count) bad.Add(name + ": tekrarlanan kimlik");
            foreach (var u in ks.Units) Valid(name, u.Context, u.Source, u.Source, bad);
            var again = new KsScript(ks.Apply(u => Mark + u.Source));
            if (again.Units.Count != ks.Units.Count) { bad.Add(name + ": birim sayisi degisti"); return ks.Units.Count; }
            for (int i = 0; i < ks.Units.Count; i++)
                if (again.Units[i].Context != ks.Units[i].Context || again.Units[i].Source != Mark + ks.Units[i].Source)
                    bad.Add(name + " [" + ks.Units[i].Context + "] geri okunamadi: " + again.Units[i].Source);
            if (again.Apply(u => "") != ks.Apply(u => "")) bad.Add(name + ": metin disindaki kisimlar degisti");
            return ks.Units.Count;
        }

        static int CheckData(string name, string text, List<string> bad)
        {
            var k = DataText.KindOf(name);
            var units = DataText.Parse(k, text);
            if (units.Count == 0) bad.Add(name + ": hic metin bulunamadi");
            if (DataText.Apply(k, text, units, u => u.Source) != text) bad.Add(name + ": geri yazilan metin ayni degil");
            foreach (var u in units) Valid(name, u.Context, u.Source, u.Source, bad);
            string marked = DataText.Apply(k, text, units, u => Mark + u.Source);
            var again = DataText.Parse(k, marked);
            if (again.Count != units.Count) { bad.Add(name + ": birim sayisi degisti"); return units.Count; }
            for (int i = 0; i < units.Count; i++)
                if (again[i].Source != Mark + units[i].Source || (k != DataKind.Fortune && again[i].Context != units[i].Context))
                    bad.Add(name + " [" + units[i].Context + "] geri okunamadi: " + again[i].Source);
            if (DataText.Apply(k, marked, again, u => "") != DataText.Apply(k, text, units, u => "")) bad.Add(name + ": metin disindaki kisimlar degisti");
            return units.Count;
        }

        static Dictionary<string, string> ReadMo(byte[] b)
        {
            int n = BitConverter.ToInt32(b, 8), o = BitConverter.ToInt32(b, 12), t = BitConverter.ToInt32(b, 16);
            var r = new Dictionary<string, string>();
            Func<int, string> s = at => Encoding.UTF8.GetString(b, BitConverter.ToInt32(b, at + 4), BitConverter.ToInt32(b, at));
            for (int i = 0; i < n; i++) r[s(o + 8 * i)] = s(t + 8 * i);
            return r;
        }

        static void CheckMo(Xp3Reader x, string name, List<string> bad)
        {
            var po = PoFile.Parse(TextCodec.Decode(x.Read(x.Find(name + ".po"))));
            var ours = ReadMo(po.ToMoBytes());
            var theirs = ReadMo(x.Read(x.Find(name + ".mo")));
            int diff = theirs.Count(kv => kv.Key != "" && (!ours.ContainsKey(kv.Key) || ours[kv.Key] != kv.Value)) + Math.Abs(ours.Count - theirs.Count);
            if (diff > 0) bad.Add(name + ".mo: orijinalden farkli " + diff + " girdi");
            var again = PoFile.Parse(Encoding.UTF8.GetString(po.ToGameBytes()));
            if (!again.Entries.Select(e => e.Key + "=" + e.Translation).SequenceEqual(po.Entries.Select(e => e.Key + "=" + e.Translation))) bad.Add(name + ".po: yazilan dosya ayni okunmuyor");
        }
    }
}
