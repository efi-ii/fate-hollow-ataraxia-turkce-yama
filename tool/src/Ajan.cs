// Çeviri ajanları için komutlar: iş dağıtma (kilit), parça çıkarma, çeviri yazma + doğrulama.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace FhaCeviri
{
    static class Ajan
    {
        static string Root;      // proje kökü (ceviri klasörünün bir üstü)
        static string PoDir;     // ceviri\po
        static string LockDir;   // ilerleme\kilit
        static string LogFile;   // ilerleme\gunluk.txt
        static readonly TimeSpan StaleLock = TimeSpan.FromMinutes(90);

        public static readonly string[] Commands = { "al", "parca", "yaz", "birak", "ilerleme", "kilit-temizle", "tm", "sira" };

        public static int Run(string[] argv)
        {
            Root = FindRoot();
            PoDir = Path.Combine(Root, "ceviri", "po");
            LockDir = Path.Combine(Root, "ilerleme", "kilit");
            LogFile = Path.Combine(Root, "ilerleme", "gunluk.txt");
            Directory.CreateDirectory(LockDir);
            {
                var rest = argv.Skip(1).ToArray();
                switch (argv[0])
                {
                    case "al": return CmdClaim(rest);
                    case "parca": return CmdChunk(rest);
                    case "yaz": return CmdWrite(rest);
                    case "birak": return CmdRelease(rest);
                    case "ilerleme": return CmdStatus();
                    case "kilit-temizle": return CmdClearLocks();
                    case "tm": return CmdTm(rest);
                    case "sira": return CmdOrder();
                    default: throw new Exception("bilinmeyen komut: " + argv[0]);
                }
            }
        }

        static string FindRoot()
        {
            var d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (d != null)
            {
                if (Directory.Exists(Path.Combine(d.FullName, "ceviri", "po"))) return d.FullName;
                d = d.Parent;
            }
            throw new Exception("proje koku bulunamadi");
        }

        // ------------------------------------------------------------ dosya sırası
        // Hikâye sırası; aynı gruptakiler gün ve sahne numarasına göre dizilir.
        static readonly string[] Order = { "真・冒頭", "衛宮邸・夜開始", "街編", "学校", "衛宮邸・", "柳洞寺", "街・特別編", "衛宮邸・夜マップ", "夜編", "ランサー港",
            "カレン", "裏マップ", "魔境編", "合宿編", "おみくじ", "絵馬", "花札" };

        static Tuple<int, int, int, string> SortKey(string rel)
        {
            string name = Path.GetFileNameWithoutExtension(rel);
            int group = Order.Length;
            // en uzun eslesen on ek kazanir
            foreach (var o in Order.Where(o => name.StartsWith(o)).OrderByDescending(o => o.Length).Take(1)) group = Array.IndexOf(Order, o);
            var m = Regex.Match(name, @"(\d)日目");
            int day = m.Success ? int.Parse(m.Groups[1].Value) : 0;
            if (day > 0) group = 2;   // 1.-4. gunlerin sahneleri gun gun
            var m2 = Regex.Match(name, @"-(\d+)");
            return Tuple.Create(rel.StartsWith("arayuz") ? 90 : group, day, m2.Success ? int.Parse(m2.Groups[1].Value) : -1, name);
        }

        static List<string> AllFiles()
        {
            return Directory.GetFiles(PoDir, "*.po", SearchOption.AllDirectories)
                .Select(f => f.Substring(PoDir.Length + 1))
                .Where(r => !r.EndsWith("settings.po"))
                .OrderBy(r => SortKey(r)).ToList();
        }

        static string Full(string po)
        {
            if (File.Exists(po)) return Path.GetFullPath(po);
            string p = Path.Combine(PoDir, po);
            if (File.Exists(p)) return p;
            throw new Exception("dosya yok: " + po);
        }
        static string Rel(string full) { return full.Substring(PoDir.Length + 1); }
        static string LockPath(string rel) { return Path.Combine(LockDir, rel.Replace(Path.DirectorySeparatorChar, '_') + ".lock"); }

        static int Untranslated(PoFile po) { return po.Messages.Count(e => !e.IsTranslated && e.Id.Length > 0); }

        static void Log(string msg)
        {
            File.AppendAllText(LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  " + msg + "\r\n", new UTF8Encoding(false));
        }

        // ------------------------------------------------------------ al
        static int CmdClaim(string[] a)
        {
            string who = a.Length > 0 ? a[0] : "ajan";
            // ilerleme\haric.txt: dagitilmayacak dosyalar
            string hp = Path.Combine(Root, "ilerleme", "haric.txt");
            var skip = new HashSet<string>(File.Exists(hp) ? File.ReadAllLines(hp, Encoding.UTF8).Select(l => l.Trim()) : new string[0]);
            foreach (var rel in AllFiles())
            {
                if (skip.Contains(rel)) continue;
                string lp = LockPath(rel);
                if (File.Exists(lp))
                {
                    if (DateTime.Now - File.GetLastWriteTime(lp) < StaleLock) continue;
                    try { File.Delete(lp); } catch { continue; }
                }
                var po = PoFile.Load(Path.Combine(PoDir, rel));
                int left = Untranslated(po);
                if (left == 0) continue;
                try
                {
                    using (var fs = new FileStream(lp, FileMode.CreateNew, FileAccess.Write))
                    {
                        var b = Encoding.UTF8.GetBytes(who + " " + DateTime.Now.ToString("s"));
                        fs.Write(b, 0, b.Length);
                    }
                }
                catch (IOException) { continue; }
                Log(who + " aldi: " + rel + " (" + left + " satir)");
                Console.WriteLine(Path.Combine(PoDir, rel));
                Console.WriteLine("# kalan satir: " + left + " / " + po.Messages.Count());
                return 0;
            }
            Console.WriteLine("BITTI: alinacak dosya kalmadi.");
            return 3;
        }

        static int CmdRelease(string[] a)
        {
            string rel = Rel(Full(a[0]));
            string lp = LockPath(rel);
            if (File.Exists(lp)) File.Delete(lp);
            var po = PoFile.Load(Full(a[0]));
            Log("birakildi: " + rel + " (kalan " + Untranslated(po) + ")");
            Console.WriteLine("kilit kaldirildi: " + rel);
            return 0;
        }

        static int CmdClearLocks()
        {
            int n = 0;
            foreach (var f in Directory.GetFiles(LockDir, "*.lock")) { File.Delete(f); n++; }
            Console.WriteLine(n + " kilit silindi.");
            return 0;
        }

        // ------------------------------------------------------------ parca
        static string Enc(string s) { return s.Replace("\\", "\\\\").Replace("\n", "\\n"); }
        static string Dec(string s)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    if (s[i + 1] == 'n') { sb.Append('\n'); i++; continue; }
                    if (s[i + 1] == '\\') { sb.Append('\\'); i++; continue; }
                }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        static string Speaker(PoEntry e)
        {
            foreach (var c in e.ExtractedComments)
            {
                var m = Regex.Match(c, @"^ses:\s*\S+\s*\((.*)\)");
                if (m.Success) return m.Groups[1].Value;
                if (c.StartsWith("karakter adi")) return c;
            }
            return null;
        }

        static int CmdChunk(string[] a)
        {
            string full = Full(a[0]);
            int n = a.Length > 1 ? int.Parse(a[1]) : 60;
            var po = PoFile.Load(full);
            var msgs = po.Messages.ToList();
            int first = msgs.FindIndex(e => !e.IsTranslated && e.Id.Length > 0);
            if (first < 0) { Console.WriteLine("BITTI: bu dosyada cevrilmemis satir yok."); return 3; }
            var sb = new StringBuilder();
            sb.AppendLine("### DOSYA: " + Rel(full) + "   kalan: " + Untranslated(po) + " / " + msgs.Count);
            sb.AppendLine("### BAGLAM (onceki satirlar, CEVIRMEYIN)");
            for (int i = Math.Max(0, first - 6); i < first; i++)
            {
                var e = msgs[i];
                sb.AppendLine("EN: " + Enc(e.Id));
                if (e.IsTranslated) sb.AppendLine("TR: " + Enc(e.Translation));
            }
            sb.AppendLine("### CEVRILECEK");
            int count = 0;
            for (int i = first; i < msgs.Count && count < n; i++)
            {
                var e = msgs[i];
                if (e.IsTranslated || e.Id.Length == 0) continue;
                string sp = Speaker(e);
                sb.Append('@').Append(i);
                if (sp != null) sb.Append("  {").Append(sp).Append('}');
                if (e.IsFuzzy && e.Translation.Length > 0) sb.Append("  (eski ceviri: ").Append(Enc(e.Translation)).Append(')');
                sb.AppendLine();
                sb.AppendLine(Enc(e.Id));
                count++;
            }
            Console.Write(sb.ToString());
            return 0;
        }

        // ------------------------------------------------------------ yaz + doğrulama
        static string Validate(string rel, PoEntry e, ref string tr)
        {
            if (tr.Trim().Length == 0) return "bos ceviri";
            string game = Project.GameNameOf(rel);
            if (game == null) return Project.PlaceholdersMatch(e.Id, tr) ? null : "%s/%d yer tutuculari uyusmuyor";
            var errs = new List<string>(); string f;
            Project.ValidateEntry(game, e.Context, e.Id, tr, errs, new List<string>(), out f);
            tr = f;
            return errs.Count == 0 ? null : string.Join("; ", errs);
        }

        static int CmdWrite(string[] a)
        {
            string full = Full(a[0]);
            var po = PoFile.Load(full);
            var msgs = po.Messages.ToList();
            var lines = File.ReadAllLines(a[1], Encoding.UTF8);
            int ok = 0; var errors = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                var m = Regex.Match(lines[i].Trim().TrimStart('﻿'), @"^@(\d+)\b");
                if (!m.Success) continue;
                int idx = int.Parse(m.Groups[1].Value);
                // çeviri: bir sonraki boş olmayan satır
                int j = i + 1;
                while (j < lines.Length && lines[j].Trim().Length == 0) j++;
                if (j >= lines.Length || Regex.IsMatch(lines[j].Trim(), @"^@\d+\b")) { errors.Add("@" + idx + ": ceviri satiri yok"); continue; }
                string tr = Dec(lines[j].Trim());
                i = j;
                if (idx < 0 || idx >= msgs.Count) { errors.Add("@" + idx + ": gecersiz numara"); continue; }
                var e = msgs[idx];
                // orijinalin baş/son boşluklarını koru
                string lead = e.Id.Substring(0, e.Id.Length - e.Id.TrimStart().Length);
                string trail = e.Id.Substring(e.Id.TrimEnd().Length);
                tr = lead + tr.Trim() + trail;
                string err = Validate(Rel(full), e, ref tr);
                if (err != null) { errors.Add("@" + idx + ": " + err + "\n     EN: " + Enc(e.Id)); continue; }
                e.Translation = tr;
                e.Flags.Remove("fuzzy");
                ok++;
            }
            po.Save(full);
            string lp = LockPath(Rel(full));
            if (File.Exists(lp)) File.SetLastWriteTime(lp, DateTime.Now);
            Console.WriteLine("yazildi: " + ok + " satir.  hatali: " + errors.Count + ".  dosyada kalan: " + Untranslated(po));
            foreach (var er in errors) Console.WriteLine("  " + er);
            if (errors.Count > 0) Console.WriteLine("Hatali satirlar yazilmadi; 'parca' komutu onlari tekrar verecek, duzeltip yeniden yazin.");
            return errors.Count > 0 ? 4 : 0;
        }

        // ------------------------------------------------------------ durum / tm / sira
        static int CmdStatus()
        {
            int total = 0, done = 0, files = 0, filesDone = 0;
            foreach (var rel in AllFiles())
            {
                var po = PoFile.Load(Path.Combine(PoDir, rel));
                int t = po.Messages.Count(e => e.Id.Length > 0);
                int d = t - Untranslated(po);
                total += t; done += d; files++; if (d == t) filesDone++;
            }
            Console.WriteLine(string.Format("Toplam: {0}/{1} satir (%{2:0.0}), {3}/{4} dosya tamam", done, total, 100.0 * done / Math.Max(1, total), filesDone, files));
            var locks = Directory.GetFiles(LockDir, "*.lock");
            Console.WriteLine("Aktif kilit: " + locks.Length);
            foreach (var l in locks)
                Console.WriteLine("  " + Path.GetFileNameWithoutExtension(l) + "  <- " + File.ReadAllText(l) + "  (son islem " + File.GetLastWriteTime(l).ToString("HH:mm") + ")");
            return 0;
        }

        static int CmdTm(string[] a)
        {
            // kısa sözlerin ("That's right.") çevirisi bağlama göre değişir; varsayılan en az 5 kelime
            int minWords = a.Length > 0 ? int.Parse(a[0]) : 5;
            var mem = new Dictionary<string, string>();
            var all = AllFiles();
            foreach (var rel in all)
                foreach (var e in PoFile.Load(Path.Combine(PoDir, rel)).Messages)
                    if (e.IsTranslated && e.Id.Length > 0 && !mem.ContainsKey(e.Id)) mem[e.Id] = e.Translation;
            int filled = 0;
            foreach (var rel in all)
            {
                if (File.Exists(LockPath(rel))) continue; // ajan üzerinde çalışıyor
                string p = Path.Combine(PoDir, rel);
                var po = PoFile.Load(p); int f = 0;
                foreach (var e in po.Messages)
                {
                    string t;
                    if (!e.IsTranslated && e.Id.Length > 0 && e.Id.Split(' ').Length >= minWords && mem.TryGetValue(e.Id, out t) && Validate(rel, e, ref t) == null) { e.Translation = t; e.Flags.Remove("fuzzy"); f++; }
                }
                if (f > 0) { po.Save(p); filled += f; }
            }
            Console.WriteLine("TM ile doldurulan satir: " + filled);
            return 0;
        }

        static int CmdOrder()
        {
            foreach (var rel in AllFiles()) Console.WriteLine(rel);
            return 0;
        }
    }
}
