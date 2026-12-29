using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace FhaCeviri
{
    /// <summary>TextLine: a story line. AttrText: text="..." of @align/@onlyhistory. Quiz: a string inside an @iscript quiz block.</summary>
    public enum UnitKind { TextLine, AttrText, Quiz }

    /// <summary>One translatable piece of a .ks script.</summary>
    public class KsUnit
    {
        public UnitKind Kind;
        public int Line;            // 0-based line index
        public string Context;      // "<label>.<n>" / "<label>.m<n>" (AttrText) / "<label>.q<n>" (Quiz); stable id inside the file
        public string Prefix = "";  // indentation and effect tags before the text (kept as-is)
        public string Suffix = "";  // effect / line-control tags after the text (kept as-is)
        public string Source;       // what the translator sees
        public string Voice;        // voice file of the line, if any
        public string Speaker;      // name= / chara= of the @say / @talk command, if any
        public int Start, Length;   // AttrText, Quiz: span of the text between the quotes
    }

    public class KsScript
    {
        public string[] Lines;
        readonly string[] ends;     // line terminators; the game's files mix \r\n, \n and \r\r\n
        public List<KsUnit> Units = new List<KsUnit>();
        readonly List<int> textLines = new List<int>();

        const string Tag = @"\[(?!\[)/?[A-Za-z_0-9]+(?:[^\]""]|""[^""]*"")*\]";
        static readonly Regex TagRe = new Regex(@"\[(?!\[)(/?[A-Za-z_0-9]+)(?:[^\]""]|""[^""]*"")*\]");
        static readonly Regex Trailing = new Regex(Tag + @"[ \t]*$", RegexOptions.RightToLeft);
        static readonly Regex Leading = new Regex(@"^(?:[ \t　]+|" + Tag + ")");
        static readonly Regex AttrTextRe = new Regex(@"\btext=""([^""]*)""");
        static readonly Regex VoiceCmd = new Regex(@"[@\[](?:say|hfsay|talk)\b([^\]]*)");
        static readonly Regex VoiceStorage = new Regex(@"\b(?:storage|no)=""?([^\s""\]]+)");
        static readonly Regex VoiceName = new Regex(@"\b(?:name|chara)=""?([^\s""\]]+)");
        static readonly Regex QuizQuestion = new Regex(@"^\s*question\s*:\s*""((?:[^""\\]|\\.)*)""");
        static readonly Regex QuizAnswer = new Regex(@"^\s*""[　※]((?:[^""\\]|\\.)*)""");

        // Tags that belong to the visible text: never hidden from the translator.
        static readonly Regex TextTag = new Regex(@"^(line\d*|rf|resetfont|font|large|small|heart|ruby|block|hfkw|hfekw|hfu|hfl|cm|br|r|if|else|elsif|endif|indent|endindent|align|ch|emb|graph)$");
        // Text tags whose count may differ in a translation (only reported).
        static readonly Regex HarmlessTag = new Regex(@"^(line\d*|heart|br|r)$");

        public KsScript(string text)
        {
            var parts = Regex.Split(text, @"(\r*\n|\r+)");   // text, end, text, end, ..., text
            Lines = parts.Where((s, i) => i % 2 == 0).ToArray();
            ends = parts.Where((s, i) => i % 2 == 1).Concat(new[] { "" }).ToArray();
            Parse();
        }

        static string TagName(string tag) { return TagRe.Match(tag).Groups[1].Value.ToLowerInvariant(); }

        void Parse()
        {
            string label = "_", voice = null, speaker = null;
            int nText = 0, nAttr = 0, nQuiz = 0;
            bool inScript = false;
            for (int i = 0; i < Lines.Length; i++)
            {
                string l = Lines[i], t = l.TrimStart('\t');   // KAG skips leading tabs
                if (inScript)
                {
                    if (t.StartsWith("@endscript")) { inScript = false; continue; }
                    var q = QuizQuestion.Match(l);
                    if (!q.Success) q = QuizAnswer.Match(l);
                    if (q.Success && q.Groups[1].Length > 0)
                        Units.Add(new KsUnit
                        {
                            Kind = UnitKind.Quiz, Line = i, Context = label + ".q" + nQuiz++,
                            Source = Unescape(q.Groups[1].Value), Start = q.Groups[1].Index, Length = q.Groups[1].Length
                        });
                    continue;
                }
                if (t.Length == 0 || t[0] == ';') continue;
                if (t[0] == '*')
                {
                    int bar = t.IndexOf('|');
                    label = (bar < 0 ? t.Substring(1) : t.Substring(1, bar - 1)).Trim();
                    if (label.Length == 0) label = "_";
                    nText = nAttr = nQuiz = 0;
                    continue;
                }
                if (t[0] == '@')
                {
                    if (t.StartsWith("@iscript")) { inScript = true; continue; }
                    ReadVoice(t, ref voice, ref speaker);
                    if (t.StartsWith("@align") || t.StartsWith("@onlyhistory"))
                    {
                        var m = AttrTextRe.Match(l);
                        if (m.Success && m.Groups[1].Value.Trim(' ', '　').Length > 0)
                            Units.Add(new KsUnit
                            {
                                Kind = UnitKind.AttrText, Line = i, Context = label + ".m" + nAttr++,
                                Source = m.Groups[1].Value, Start = m.Groups[1].Index, Length = m.Groups[1].Length
                            });
                    }
                    continue;
                }
                textLines.Add(i);
                if (TagRe.Replace(l, "").Trim().Length == 0 && !l.Contains("[ruby")) continue;   // String.Trim removes U+3000 too
                ReadVoice(l, ref voice, ref speaker);

                int a = 0, b = l.Length;
                while (true)
                {
                    var m = Leading.Match(l.Substring(a));
                    if (!m.Success || (m.Value[0] == '[' && TextTag.IsMatch(TagName(m.Value)))) break;
                    a += m.Length;
                }
                while (b > a)
                {
                    string s = l.Substring(a, b - a);
                    var m = Trailing.Match(s);
                    if (!m.Success || TextTag.IsMatch(TagName(m.Value))) break;
                    b = a + m.Index;
                }
                while (b > a && (l[b - 1] == ' ' || l[b - 1] == '\t' || l[b - 1] == '　')) b--;
                string src = l.Substring(a, b - a);
                if (!TagRe.Replace(src, "").Any(char.IsLetterOrDigit) && !src.Contains("[ruby")) continue;   // only quotes, dashes, dots
                Units.Add(new KsUnit
                {
                    Kind = UnitKind.TextLine, Line = i, Context = label + "." + nText++,
                    Prefix = l.Substring(0, a), Suffix = l.Substring(b), Source = src, Voice = voice, Speaker = speaker
                });
                voice = speaker = null;
            }
        }

        static void ReadVoice(string l, ref string voice, ref string speaker)
        {
            var c = VoiceCmd.Match(l);
            if (!c.Success) return;
            var s = VoiceStorage.Match(c.Groups[1].Value);
            var n = VoiceName.Match(c.Groups[1].Value);
            if (s.Success || l[0] == '@') voice = s.Success ? s.Groups[1].Value : null;
            if (n.Success || l[0] == '@') speaker = n.Success ? n.Groups[1].Value : null;
        }

        static string Unescape(string s) { return Regex.Replace(s, @"\\([\\""])", "$1"); }
        static string EscapeTjs(string s) { return s.Replace("\\", "\\\\").Replace("\"", "\\\""); }

        /// <summary>Applies translations. halfWidthSpaces: the engine does this itself only when the language is named "english".</summary>
        public string Apply(Func<KsUnit, string> translate, bool halfWidthSpaces = false)
        {
            var o = (string[])Lines.Clone();
            foreach (var u in Units)
            {
                string tr = translate(u);
                if (tr == null) continue;
                if (u.Kind == UnitKind.TextLine) o[u.Line] = u.Prefix + tr + u.Suffix;
                else o[u.Line] = Lines[u.Line].Substring(0, u.Start) + (u.Kind == UnitKind.Quiz ? EscapeTjs(tr) : tr) + Lines[u.Line].Substring(u.Start + u.Length);
            }
            if (halfWidthSpaces)
                foreach (int i in textLines)
                    o[i] = Regex.Replace(o[i], "(" + Tag + ")|　", m => m.Groups[1].Success ? m.Value : " ");
            return string.Concat(o.Select((s, i) => s + ends[i]));
        }

        // ------------------------------------------------------------------ validation
        static string Sorted(IEnumerable<string> tags) { return string.Join(" ", tags.OrderBy(x => x, StringComparer.Ordinal)); }

        public static UnitKind KindOf(string context)
        {
            var m = Regex.Match(context ?? "", @"\.([mq])\d+$");
            return !m.Success ? UnitKind.TextLine : m.Groups[1].Value == "m" ? UnitKind.AttrText : UnitKind.Quiz;
        }

        /// <summary>
        /// Checks a translation against its source. An error makes the build keep the source line,
        /// warnings are only reported. 'fixedText' is the text to use.
        /// </summary>
        public static void Validate(UnitKind kind, string source, string tr, List<string> errors, List<string> warnings, out string fixedText)
        {
            tr = Regex.Replace(tr, @"\s*[\r\n]+\s*", " ").Replace("\t", " ");
            if (kind == UnitKind.AttrText)
            {
                bool open = true;
                tr = Regex.Replace(tr, "\"", m => { open = !open; return open ? "”" : "“"; });
            }
            fixedText = tr;
            if (kind != UnitKind.TextLine) return;

            if (tr.Length > 0 && "@*;".IndexOf(tr[0]) >= 0 && source[0] != tr[0])
                errors.Add("satir '" + tr[0] + "' ile baslayamaz (KAG bunu komut/etiket/yorum sanar)");

            string bare = TagRe.Replace(tr.Replace("[[", ""), "");
            if (bare.Contains("[") || bare.Contains("]"))
                if (!TagRe.Replace(source.Replace("[[", ""), "").Contains("]"))
                    errors.Add("tek basina [ veya ] var (metinde [ yazmak icin [[ kullanin)");

            var st = TagRe.Matches(source).Cast<Match>().ToList();
            var tt = TagRe.Matches(tr).Cast<Match>().ToList();
            Func<Match, string> name = m => m.Groups[1].Value.ToLowerInvariant();
            // ruby text is translatable; harmless tags may move or change in number; the rest must be identical
            Func<Match, string> norm = m => name(m) == "ruby" ? "[ruby text=…]" : m.Value;
            string a = Sorted(st.Where(m => !HarmlessTag.IsMatch(name(m))).Select(norm));
            string b = Sorted(tt.Where(m => !HarmlessTag.IsMatch(name(m))).Select(norm));
            if (a != b) errors.Add("etiketler uyusmuyor. Kaynak: " + a + "  Ceviri: " + b);
            foreach (var m in tt.Where(m => HarmlessTag.IsMatch(name(m)) && !Regex.IsMatch(m.Value, @"^\[(line( len=\d+)?|line\d+|heart|br|r)\]$")))
                if (!st.Any(x => x.Value == m.Value)) errors.Add("bozuk etiket: " + m.Value);
            string ha = Sorted(st.Where(m => HarmlessTag.IsMatch(name(m))).Select(name));
            string hb = Sorted(tt.Where(m => HarmlessTag.IsMatch(name(m))).Select(name));
            if (ha != hb) warnings.Add("bicim etiketi sayisi farkli. Kaynak: " + ha + "  Ceviri: " + hb);
        }
    }
}
