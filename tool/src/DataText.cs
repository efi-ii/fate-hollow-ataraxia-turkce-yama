using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace FhaCeviri
{
    public enum DataKind { None, Flowchart, SceneList, Fortune, Tutorial, IriyaBlocks, IriyaTalk, IriyaQuiz, IriyaHints, VoiceNames }

    public class DataUnit
    {
        public string Context, Source, Comment;
        public int Start, Length;   // span in the file text
    }

    /// <summary>
    /// Hollow Ataraxia's plain data files: flowcharts (.fcf), scene list, shrine fortunes, hanafuda tutorial and
    /// the "Iriya" minigame texts. Only the visible text is touched; everything else stays byte for byte.
    /// </summary>
    public static class DataText
    {
        public static DataKind KindOf(string name)
        {
            string f = Path.GetFileName(name).ToLowerInvariant();
            if (f.EndsWith(".fcf")) return DataKind.Flowchart;
            switch (f)
            {
                case "シーン一覧.txt": return DataKind.SceneList;
                case "おみくじデータ.txt": return DataKind.Fortune;
                case "tutorial.txt": return DataKind.Tutorial;
                case "ir_itemlist.txt": return DataKind.IriyaBlocks;
                case "ir_talk.txt": return DataKind.IriyaTalk;
                case "ir_quiz.txt": return DataKind.IriyaQuiz;
                case "ir_stage2.txt": return DataKind.IriyaHints;
                case "voice-names.dic": return DataKind.VoiceNames;
            }
            return DataKind.None;
        }

        struct Line { public int Pos; public string Text; }

        static List<Line> SplitLines(string s)
        {
            var r = new List<Line>();
            foreach (Match m in Regex.Matches(s, @"([^\r\n]*)(\r*\n|\r+|$)"))
            {
                if (m.Length == 0 && m.Index == s.Length && r.Count > 0) break;
                r.Add(new Line { Pos = m.Index, Text = m.Groups[1].Value });
            }
            return r;
        }

        public static List<DataUnit> Parse(DataKind kind, string text)
        {
            var units = new List<DataUnit>();
            var lines = SplitLines(text);
            Action<string, string, int, int> add = (ctx, comment, start, len) =>
            {
                if (text.Substring(start, len).Trim().Length > 0)
                    units.Add(new DataUnit { Context = ctx, Comment = comment, Start = start, Length = len, Source = Decode(kind, text.Substring(start, len)) });
            };
            switch (kind)
            {
                case DataKind.Flowchart: ParseFlow(lines, add); break;
                case DataKind.SceneList:
                    foreach (var l in lines)
                    {
                        var c = Cells(l, '\t');
                        if (l.Text.StartsWith("#") || c.Count < 5) continue;
                        int len = VisibleLength(c[2].Text);
                        add(c[3].Text + "-" + c[4].Text, "sahne adi: " + c[0].Text + " / " + c[1].Text, c[2].Pos, len);
                    }
                    break;
                case DataKind.Fortune:   // hundreds of repeated lines: the text itself is the key
                    foreach (var l in lines)
                    {
                        var c = Cells(l, '\t');
                        if (l.Text.StartsWith("#") || c.Count < 4) continue;
                        add(c[3].Text, "fal: baslik$metin  ($ isaretini koruyun)", c[3].Pos, c[3].Text.Length);
                    }
                    break;
                case DataKind.Tutorial:
                    foreach (var l in lines)
                    {
                        var c = Cells(l, '\t');
                        if (c.Count < 3 || c[0].Text == "意味" || c[0].Text == "") continue;
                        for (int i = 2; i < c.Count; i++)
                            add(c[1].Text + "." + (i - 2), i % 2 == 0 ? "egitmen" : "ogrenci", c[i].Pos, c[i].Text.Length);
                    }
                    break;
                case DataKind.IriyaHints:
                    for (int i = 0; i < lines.Count; i++) add("satir" + i, null, lines[i].Pos, lines[i].Text.Length);
                    break;
                case DataKind.IriyaBlocks: ParseBlocks(lines, l => l.StartsWith("ITEM_") && l.EndsWith(":"), l => false, add); break;
                case DataKind.IriyaTalk: ParseBlocks(lines, l => l.StartsWith("#begin"), l => l == "#end", add); break;
                case DataKind.IriyaQuiz: ParseBlocks(lines, l => l == "#q", l => l.StartsWith("#a"), add); break;
                case DataKind.VoiceNames:
                    foreach (Match m in Regex.Matches(text, @"""([^""]*)""\s*=>\s*""([^""]*)""")) add(m.Groups[1].Value, "karakter adi (ses ayarlari)", m.Groups[2].Index, m.Groups[2].Length);
                    break;
            }
            // identical keys (same scene listed twice...) get a running number; for fortunes sharing the key is the point
            if (kind != DataKind.Fortune)
            {
                var seen = new Dictionary<string, int>();
                foreach (var u in units)
                {
                    int n; seen.TryGetValue(u.Context, out n); seen[u.Context] = n + 1;
                    if (n > 0) u.Context += "#" + (n + 1);
                }
            }
            return units;
        }

        static List<Line> Cells(Line l, char sep)
        {
            var r = new List<Line>(); int p = 0;
            foreach (var s in l.Text.Split(sep)) { r.Add(new Line { Pos = l.Pos + p, Text = s }); p += s.Length + 1; }
            return r;
        }

        /// <summary>"mature text|clean text|flag": the flag name is not translatable.</summary>
        static int VisibleLength(string s) { return s.Count(c => c == '|') == 2 ? s.LastIndexOf('|') : s.Length; }

        // 0;SCENE'0'x'y'...'title'...   1;SELECTER'1'...'title'count' id'target'text:conditions' ...
        static void ParseFlow(List<Line> lines, Action<string, string, int, int> add)
        {
            for (int i = 1; i < lines.Count; i++)
            {
                int semi = lines[i].Text.IndexOf(';');
                if (semi < 0) continue;
                var f = Cells(new Line { Pos = lines[i].Pos + semi + 1, Text = lines[i].Text.Substring(semi + 1) }, '\'');
                if (f.Count < 11 || (f[0].Text != "SCENE" && f[0].Text != "SELECTER")) continue;
                AddFlow(f[10], "+-", f[1].Text + ".baslik", f[0].Text == "SCENE" ? "sahne adi" : "secim basligi", add);
                if (f[0].Text != "SELECTER" || f.Count < 12) continue;
                int n; int.TryParse(f[11].Text, out n);
                for (int j = 0; j < n && 14 + j * 3 < f.Count; j++)
                {
                    var c = f[14 + j * 3];
                    string t = c.Text.Split(':')[0];
                    var m = Regex.Match(t, @"/[A-Za-z]+\d*$");   // "/search2": map icon
                    if (m.Success) t = t.Substring(0, m.Index);
                    AddFlow(new Line { Pos = c.Pos, Text = t }, "!", f[1].Text + "." + j, "secenek", add);
                }
            }
        }

        static void AddFlow(Line c, string marks, string ctx, string comment, Action<string, string, int, int> add)
        {
            int skip = c.Text.Length > 0 && marks.IndexOf(c.Text[0]) >= 0 ? 1 : 0;
            int len = VisibleLength(c.Text) - skip;
            string s = c.Text.Substring(skip, len);
            if (s == "None" || s == "なし") return;   // unused nodes
            add(ctx, comment, c.Pos + skip, len);
        }

        // Runs of non-empty lines between a start line and an end line; "#..." lines are directives.
        static void ParseBlocks(List<Line> lines, Func<string, bool> begin, Func<string, bool> end, Action<string, string, int, int> add)
        {
            string label = null; int n = 0, block = 0, from = -1;
            for (int i = 0; i <= lines.Count; i++)
            {
                string t = i < lines.Count ? lines[i].Text : "";
                bool isText = label != null && t.Trim().Length > 0 && t[0] != '#' && !begin(t);
                if (isText && from < 0) from = i;
                if (!isText && from >= 0)
                {
                    var last = lines[i - 1];
                    add(label + "." + n++, null, lines[from].Pos, last.Pos + last.Text.Length - lines[from].Pos);
                    from = -1;
                }
                if (i == lines.Count) break;
                if (begin(t)) { label = t == "#q" ? "soru" + ++block : t.Trim('#', ':'); n = 0; }
                else if (end(t)) label = null;
            }
        }

        static string Decode(DataKind k, string s)
        {
            return k == DataKind.Tutorial ? s.Replace("\\n", "\n") : Regex.Replace(s, @"\r*\n|\r+", "\n");
        }

        /// <summary>original: the text being replaced; its own line terminators are reused.</summary>
        static string Encode(DataKind k, string s, string original)
        {
            if (k == DataKind.Tutorial) return s.Replace("\n", "\\n");
            var ends = Regex.Matches(original, @"\r*\n|\r+"); int i = 0;
            return Regex.Replace(s, "\n", m => i < ends.Count ? ends[i++].Value : "\r\n");
        }

        public static string Apply(DataKind kind, string text, List<DataUnit> units, Func<DataUnit, string> translate)
        {
            var sb = new StringBuilder(); int pos = 0;
            foreach (var u in units.OrderBy(x => x.Start))
            {
                string tr = translate(u);
                if (tr == null) continue;
                sb.Append(text, pos, u.Start - pos).Append(Encode(kind, tr, text.Substring(u.Start, u.Length)));
                pos = u.Start + u.Length;
            }
            return sb.Append(text, pos, text.Length - pos).ToString();
        }

        static int Count(string s, char c) { return s.Count(x => x == c); }

        public static void Validate(DataKind kind, string context, string source, string tr, List<string> errors, List<string> warnings, out string fixedText)
        {
            tr = tr.Replace("\r\n", "\n").Replace('\t', ' ');
            bool multi = kind == DataKind.Tutorial || kind == DataKind.IriyaBlocks || kind == DataKind.IriyaTalk || kind == DataKind.IriyaQuiz;
            if (!multi) tr = Regex.Replace(tr, @"\s*\n\s*", " ");
            if (kind == DataKind.Flowchart) tr = tr.Replace('\'', '’');
            if (kind == DataKind.VoiceNames) tr = tr.Replace('"', '”');
            fixedText = tr;

            if (kind == DataKind.Flowchart)
            {
                bool option = !context.Contains(".baslik");
                foreach (char c in option ? ";:/" : ";")
                    if (tr.IndexOf(c) >= 0) errors.Add("akis semasi metninde '" + c + "' kullanilamaz (dosya bicimini bozar)");
                if (tr.Length > 0 && (option ? "!" : "+-").IndexOf(tr[0]) >= 0) errors.Add("metin '" + tr[0] + "' ile baslayamaz");
            }
            if ((kind == DataKind.Flowchart || kind == DataKind.SceneList) && Count(tr, '|') != Count(source, '|'))
                errors.Add("| sayisi kaynakla ayni olmali");
            if (kind == DataKind.Fortune && Count(tr, '$') != Count(source, '$')) errors.Add("$ sayisi kaynakla ayni olmali (baslik$metin)");
            if (kind == DataKind.Fortune && Count(tr, '『') != Count(source, '『')) warnings.Add("『 』 (vurgu) sayisi farkli");
            if (kind == DataKind.Tutorial)
            {
                Func<string, string> v = s => string.Join(" ", Regex.Matches(s, "%[a-z0-9]+%").Cast<Match>().Select(m => m.Value).OrderBy(x => x, StringComparer.Ordinal));
                if (v(tr) != v(source)) errors.Add("%...% degiskenleri uyusmuyor. Kaynak: " + v(source) + "  Ceviri: " + v(tr));
            }
            if (multi && kind != DataKind.Tutorial)
            {
                var ls = tr.Split('\n');
                if (ls.Any(l => l.Trim().Length == 0)) errors.Add("bos satir olamaz (yeni sayfa / yeni kayit sayilir)");
                if (ls.Any(l => l.StartsWith("#"))) errors.Add("satir # ile baslayamaz");
            }
            if (multi && Count(tr, '\n') > Count(source, '\n')) warnings.Add("kaynaktan fazla satir var, kutuya sigmayabilir");
        }
    }
}
