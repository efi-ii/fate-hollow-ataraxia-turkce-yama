using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace FhaCeviri
{
    /// <summary>
    /// Translation project layout:
    ///   proje.ini              settings (game folder, source language, target language...)
    ///   kaynak/                readable (decoded, UTF-8) copies of the source patch's text files - reference only
    ///   po/hikaye/**.po        story text, one PO per .ks script
    ///   po/arayuz/*.po         menus, choices, status screen (translation.po, settings.po) and character names
    ///   ekler/                 files placed here replace / are added to the built archive (images, fonts, dic...)
    ///   cikti/                 build output
    /// </summary>
    public class Project
    {
        public string Dir;
        public Dictionary<string, string> Ini = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public string GameDir { get { return Ini["oyun"]; } }
        public string SourceLang { get { return Ini["kaynak"]; } }
        public string TargetLang { get { return Ini["hedef"]; } }
        public string Locale { get { return Get("locale", "tr_TR"); } }
        public string MenuName { get { return Get("menu_adi", "&Türkçe"); } }
        public string SourceArchive { get { return Path.Combine(GameDir, "patch_lang_" + SourceLang + ".xp3"); } }
        /// <summary>Pakete hic konmayan dosyalar (proje.ini: disla=ad1,ad2).</summary>
        HashSet<string> Excluded { get { return new HashSet<string>(Get("disla", "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)); } }
        public string TargetFileName { get { return "patch_lang_" + TargetLang + ".xp3"; } }

        public string StoryPoDir { get { return Path.Combine(Dir, "po", "hikaye"); } }
        public string UiPoDir { get { return Path.Combine(Dir, "po", "arayuz"); } }
        public string RefDir { get { return Path.Combine(Dir, "kaynak"); } }
        public string ExtraDir { get { return Path.Combine(Dir, "ekler"); } }

        const string CharaDic = "chara2displayname.dic";
        const string CharaPo = "karakterler.po";
        static readonly string[] UiPoNames = { "translation.po", "settings.po" };
        static readonly string[] TextExts = { ".ks", ".po", ".dic", ".tjs", ".txt", ".fcf", ".csv", ".ini", ".ksc" };
        static readonly string[] IdOnlyNames = { "locale", "language_menu_name", "translation_version" };

        public static bool IsTextFile(string name) { return TextExts.Contains(Path.GetExtension(name).ToLowerInvariant()); }

        string Get(string k, string def) { string v; return Ini.TryGetValue(k, out v) && v.Length > 0 ? v : def; }

        public static Project Open(string dir)
        {
            var p = new Project { Dir = Path.GetFullPath(dir) };
            string ini = Path.Combine(p.Dir, "proje.ini");
            if (!File.Exists(ini)) throw new Exception("proje.ini bulunamadi: " + ini + "  (once 'fhaceviri baslat' calistirin)");
            foreach (var line in File.ReadAllLines(ini, Encoding.UTF8))
            {
                var l = line.Trim();
                if (l.Length == 0 || l[0] == '#' || l[0] == ';') continue;
                int eq = l.IndexOf('=');
                if (eq > 0) p.Ini[l.Substring(0, eq).Trim()] = l.Substring(eq + 1).Trim();
            }
            foreach (var k in new[] { "oyun", "kaynak", "hedef" })
                if (!p.Ini.ContainsKey(k)) throw new Exception("proje.ini icinde '" + k + "' eksik");
            return p;
        }

        public static void CreateIni(string dir, string game, string source, string target, string locale, string menu)
        {
            Directory.CreateDirectory(dir);
            var sb = new StringBuilder();
            sb.AppendLine("# fhaceviri proje ayarlari");
            sb.AppendLine("# Oyun klasoru (patch_lang_*.xp3 dosyalarinin oldugu yer)");
            sb.AppendLine("oyun=" + game);
            sb.AppendLine("# Cevirinin kaynagi: english (patch_lang_<kaynak>.xp3)");
            sb.AppendLine("kaynak=" + source);
            sb.AppendLine("# Olusacak dil paketinin adi -> patch_lang_<hedef>.xp3  (sadece a-z 0-9 -)");
            sb.AppendLine("hedef=" + target);
            sb.AppendLine("# Windows dili bununla eslesirse oyun ilk acilista bu dili secer");
            sb.AppendLine("locale=" + locale);
            sb.AppendLine("# Oyun ici dil menusunde gorunen ad (& = kisayol harfi)");
            sb.AppendLine("menu_adi=" + menu);
            File.WriteAllText(Path.Combine(dir, "proje.ini"), sb.ToString(), new UTF8Encoding(false));
        }

        // =================================================================== init / update
        public void ExtractAndUpdate(bool verbose)
        {
            if (!File.Exists(SourceArchive)) throw new Exception("Kaynak arsiv yok: " + SourceArchive);
            Directory.CreateDirectory(ExtraDir);
            int nScripts = 0, nUnits = 0, nData = 0, nKept = 0, nFuzzy = 0;
            var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var x = new Xp3Reader(SourceArchive))
            {
                LoadSpeakers(x);
                Console.WriteLine("Kaynak: " + SourceArchive + "  (" + x.Entries.Count + " dosya)");
                foreach (var e in x.Entries)
                {
                    string ext = Path.GetExtension(e.Name).ToLowerInvariant();
                    if (!TextExts.Contains(ext)) continue;
                    byte[] data = x.Read(e);
                    string text = TextCodec.Decode(data);
                    string refPath = Path.Combine(RefDir, e.Name.Replace('/', '\\'));
                    Directory.CreateDirectory(Path.GetDirectoryName(refPath));
                    File.WriteAllText(refPath, text, new UTF8Encoding(true));

                    if (ext == ".ks")
                    {
                        var ks = new KsScript(text);
                        if (ks.Units.Count == 0) continue;
                        var po = BuildStoryPo(e.Name, ks);
                        string poPath = StoryPoPath(e.Name);
                        int kept, fuzzy;
                        Merge(po, poPath, out kept, out fuzzy);
                        po.Save(poPath);
                        written.Add(Path.GetFullPath(poPath));
                        nScripts++; nUnits += ks.Units.Count; nKept += kept; nFuzzy += fuzzy;
                        if (verbose) Console.WriteLine("  " + e.Name + ": " + ks.Units.Count + " satir");
                    }
                    else if (UiPoNames.Contains(Path.GetFileName(e.Name).ToLowerInvariant()))
                    {
                        var po = BuildUiPo(PoFile.Parse(text));
                        string poPath = Path.Combine(UiPoDir, Path.GetFileName(e.Name).ToLowerInvariant());
                        int kept, fuzzy;
                        Merge(po, poPath, out kept, out fuzzy);
                        po.Save(poPath);
                        nKept += kept; nFuzzy += fuzzy;
                        Console.WriteLine("  arayuz: " + Path.GetFileName(poPath) + " (" + po.Messages.Count() + " girdi)");
                    }
                    else if (DataText.KindOf(e.Name) != DataKind.None)
                    {
                        var units = DataText.Parse(DataText.KindOf(e.Name), text);
                        if (units.Count == 0) continue;
                        var po = BuildDataPo(e.Name, units);
                        int kept, fuzzy;
                        Merge(po, DataPoPath(e.Name), out kept, out fuzzy);
                        po.Save(DataPoPath(e.Name));
                        nKept += kept; nFuzzy += fuzzy; nData += po.Messages.Count();
                        if (verbose) Console.WriteLine("  " + e.Name + ": " + po.Messages.Count() + " girdi");
                    }
                    else if (Path.GetFileName(e.Name).ToLowerInvariant() == CharaDic)
                    {
                        var po = BuildCharaPo(text);
                        string poPath = Path.Combine(UiPoDir, CharaPo);
                        int kept, fuzzy;
                        Merge(po, poPath, out kept, out fuzzy);
                        po.Save(poPath);
                        nKept += kept; nFuzzy += fuzzy;
                        Console.WriteLine("  arayuz: " + CharaPo + " (" + po.Messages.Count() + " girdi)");
                    }
                }
            }
            Console.WriteLine(string.Format("Hikaye: {0} script, {1} metin satiri.  Veri dosyalari (akis semasi, fal, mini oyun...): {2} girdi.", nScripts, nUnits, nData));
            if (Directory.Exists(StoryPoDir))
            {
                var orphans = Directory.GetFiles(StoryPoDir, "*.po", SearchOption.AllDirectories)
                    .Where(f => !written.Contains(Path.GetFullPath(f))).ToList();
                if (orphans.Count > 0)
                {
                    Console.WriteLine("Dikkat: su po dosyalarinin scripti kaynakta yok (derlemede kullanilmaz, isterseniz silin):");
                    foreach (var o in orphans) Console.WriteLine("  " + o.Substring(Dir.Length + 1));
                }
            }
            if (nKept > 0) Console.WriteLine(string.Format("Mevcut ceviriler korundu: {0}  (kaynagi degistigi icin 'fuzzy' isaretlenen: {1})", nKept, nFuzzy));
        }

        string StoryPoPath(string ksName)
        {
            return Path.Combine(StoryPoDir, Path.ChangeExtension(ksName.Replace('/', '\\'), ".po"));
        }

        /// <summary>po\arayuz\akis\*.po for flowcharts, po\arayuz\*.po for the other data files.</summary>
        string DataPoPath(string name)
        {
            string f = Path.ChangeExtension(Path.GetFileName(name), ".po");
            return DataText.KindOf(name) == DataKind.Flowchart ? Path.Combine(UiPoDir, "akis", f) : Path.Combine(UiPoDir, f);
        }

        /// <summary>hikaye\x.po -> x.ks, arayuz\akis\x.po -> x.fcf ...; null = translation.po, settings.po, karakterler.po</summary>
        public static string GameNameOf(string relPo)
        {
            string n = Path.GetFileNameWithoutExtension(relPo);
            if (relPo.StartsWith("hikaye")) return n + ".ks";
            return new[] { n + ".fcf", n + ".txt", n + ".dic" }.FirstOrDefault(f => DataText.KindOf(f) != DataKind.None && (f.EndsWith(".fcf") == relPo.Contains("akis")));
        }

        PoFile BuildDataPo(string name, List<DataUnit> units)
        {
            var po = new PoFile();
            po.Entries.Add(MakeHeader(name));
            var seen = new HashSet<string>();
            foreach (var u in units)
            {
                if (!seen.Add(u.Context)) continue;
                var e = new PoEntry { Context = u.Context, Id = u.Source };
                if (u.Comment != null) e.ExtractedComments.Add(u.Comment);
                po.Entries.Add(e);
            }
            return po;
        }

        PoFile BuildStoryPo(string ksName, KsScript ks)
        {
            var po = new PoFile();
            po.Entries.Add(MakeHeader(ksName));
            foreach (var u in ks.Units)
            {
                var e = new PoEntry { Context = u.Context, Id = u.Source };
                e.References.Add(ksName + ":" + (u.Line + 1));
                string who = SpeakerHint(u);
                if (who != null) e.ExtractedComments.Add("ses: " + (u.Voice ?? "-") + "  (" + who + ")");
                if (u.Kind == UnitKind.AttrText) e.ExtractedComments.Add("ozel konumlu metin / gecmis ekrani metni");
                if (u.Kind == UnitKind.Quiz) e.ExtractedComments.Add("bilgi yarismasi");
                po.Entries.Add(e);
            }
            return po;
        }

        static readonly Dictionary<string, string> Speakers = new Dictionary<string, string>
        {
            {"SHI","Shirou"},{"RIN","Rin"},{"SAV","Saber"},{"SAK","Sakura"},{"RAD","Rider"},{"ANR","Avenger"},{"IRI","Illya"},
            {"KAR","Caren"},{"TIG","Taiga"},{"BAZ","Bazett"},{"CAS","Caster"},{"MAK","Makidera"},{"HIM","Himuro"},{"SER","Sella"},
            {"RAN","Lancer"},{"DTG","Taiga (Dojo)"},{"DIR","Illya (Dojo)"},{"MIT","Ayako"},{"ISE","Issei"},{"YUK","Yukika"},
            {"GIL","Gilgamesh"},{"SIN","Shinji"},{"KUZ","Kuzuki"},{"ARC","Archer"},{"RIZ","Leysritt"},{"KOJ","Assassin (Kojirou)"},
            {"KOT","Kotomine"},{"LVI","Luvia"},{"EUR","Euryale"},{"STH","Stheno"},{"ZOK","Zouken"},{"REI","Reikan"},
        };
        readonly Dictionary<string, string> charaNames = new Dictionary<string, string>();   // セイバー -> Saber

        void LoadSpeakers(Xp3Reader x)
        {
            var e = x.Find(CharaDic);
            if (e == null) return;
            foreach (var m in BuildCharaPo(TextCodec.Decode(x.Read(e))).Messages)
                if (m.Context.EndsWith("|0")) charaNames[m.Context.Substring(0, m.Context.Length - 2)] = m.Id;
        }

        string SpeakerHint(KsUnit u)
        {
            string who;
            if (u.Speaker != null) return charaNames.TryGetValue(u.Speaker, out who) ? who : u.Speaker;
            if (u.Voice == null) return null;
            var m = Regex.Match(u.Voice, @"_([A-Za-z]{3})_");
            if (!m.Success) return "?";
            string code = m.Groups[1].Value.ToUpperInvariant();
            return Speakers.TryGetValue(code, out who) ? who : code;
        }

        PoEntry MakeHeader(string what)
        {
            var h = new PoEntry { Id = "" };
            h.TranslatorComments.Add("Fate/hollow ataraxia - " + what);
            h.TranslatorComments.Add("Kaynak dil: " + SourceLang + "  ->  Hedef: " + TargetLang);
            h.Translation = "Project-Id-Version: fha " + what + "\n" +
                            "Language: " + Locale.Split('_')[0] + "\n" +
                            "MIME-Version: 1.0\n" +
                            "Content-Type: text/plain; charset=UTF-8\n" +
                            "Content-Transfer-Encoding: 8bit\n" +
                            "Plural-Forms: nplurals=2; plural=(n != 1);\n";
            return h;
        }

        // UI po: the game's PO is keyed by the Japanese msgid; translators get the English text as msgid.
        static string UiKey(PoEntry src) { return (src.Context != null ? src.Context + "|" : "") + src.Id; }
        static bool IsForcedUi(PoEntry src) { return src.Context != null && IdOnlyNames.Contains(src.Context); }

        PoFile BuildUiPo(PoFile src)
        {
            var po = new PoFile();
            po.Entries.Add(MakeHeader("arayuz"));
            foreach (var s in src.Messages)
            {
                if (IsForcedUi(s)) continue; // set from proje.ini
                var e = new PoEntry { Context = UiKey(s) };
                e.References.AddRange(s.References);
                if (s.Context != null) e.ExtractedComments.Add("anahtar: " + s.Context);
                e.ExtractedComments.Add("ja: " + s.Id.Replace("\n", "\\n"));
                if (s.IdPlural != null)
                {
                    e.Id = s.Str.Count > 0 && s.Str[0].Length > 0 ? s.Str[0] : s.Id;
                    e.IdPlural = s.Str.Count > 1 && s.Str[1].Length > 0 ? s.Str[1] : s.IdPlural;
                    e.Str = new List<string> { "", "" };
                }
                else
                {
                    e.Id = s.Translation.Length > 0 ? s.Translation : s.Id;
                }
                po.Entries.Add(e);
            }
            return po;
        }

        // chara2displayname.dic:   "セイバー" => ["Saber", "Saber's"],
        static readonly Regex DicLine = new Regex(@"^(\s*)""((?:[^""\\]|\\.)*)""(\s*=>\s*)\[(.*)\](\s*,?\s*)$");
        static readonly Regex DicStr = new Regex(@"""((?:[^""\\]|\\.)*)""");
        static string TjsUnescape(string s) { return s.Replace("\\\"", "\"").Replace("\\\\", "\\"); }
        static string TjsEscape(string s) { return s.Replace("\\", "\\\\").Replace("\"", "\\\""); }

        PoFile BuildCharaPo(string text)
        {
            var po = new PoFile();
            po.Entries.Add(MakeHeader("karakter adlari"));
            foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
            {
                var m = DicLine.Match(line);
                if (!m.Success) continue;
                string key = TjsUnescape(m.Groups[2].Value);
                var vals = DicStr.Matches(m.Groups[4].Value).Cast<Match>().Select(x => TjsUnescape(x.Groups[1].Value)).ToList();
                for (int i = 0; i < vals.Count; i++)
                {
                    var e = new PoEntry { Context = key + "|" + i, Id = vals[i] };
                    e.ExtractedComments.Add(i == 0 ? "karakter adi (yalin hali)" : "karakter adi - ingilizce iyelik hali (…'s); Turkcede ornegin: Saber'in");
                    po.Entries.Add(e);
                }
            }
            return po;
        }

        /// <summary>Copies translations from an existing PO into a freshly generated one.</summary>
        static void Merge(PoFile fresh, string oldPath, out int kept, out int fuzzy)
        {
            kept = 0; fuzzy = 0;
            if (!File.Exists(oldPath)) return;
            var old = PoFile.Load(oldPath).ByContext();
            foreach (var e in fresh.Messages)
            {
                PoEntry o;
                if (e.Context == null || !old.TryGetValue(e.Context, out o)) continue;
                if (o.Str.All(s => s.Length == 0)) continue;
                for (int i = 0; i < e.Str.Count && i < o.Str.Count; i++) e.Str[i] = o.Str[i];
                e.TranslatorComments.AddRange(o.TranslatorComments);
                kept++;
                if (o.Id != e.Id || o.IsFuzzy) { e.Flags.Add("fuzzy"); fuzzy++; }
            }
        }

        // =================================================================== validation
        public class Report
        {
            public int Errors, Warnings;
            public List<string> Lines = new List<string>();
            public void Add(bool err, string where, string msg)
            {
                if (err) Errors++; else Warnings++;
                Lines.Add((err ? "HATA   " : "uyari  ") + where + ": " + msg);
            }
        }

        static readonly Regex Placeholder = new Regex(@"%(\d+\$)?[-+0#]*\d*(\.\d+)?[sdifxXcu%]");

        /// <summary>Returns the text to use for this unit (translation, or null = keep source).</summary>
        static string Resolve(string file, string context, string source, PoEntry e, Report rep)
        {
            if (e == null || !e.IsTranslated) return null;
            string where = file + " [" + Short(context) + "]";
            if (e.Id != source)
            {
                rep.Add(false, where, "kaynak metin degismis, ceviri kullanilmadi (po dosyasini 'guncelle' ile yenileyin)");
                return null;
            }
            var errs = new List<string>(); var warns = new List<string>();
            string fixedText;
            ValidateEntry(file, context, source, e.Translation, errs, warns, out fixedText);
            foreach (var w in warns) rep.Add(false, where, w);
            foreach (var er in errs) rep.Add(true, where, er + "  -> kaynak metin kullanilacak");
            return errs.Count > 0 ? null : fixedText;
        }

        /// <summary>The one place that decides whether a translation is acceptable (also used by 'yaz').</summary>
        public static void ValidateEntry(string file, string context, string source, string tr, List<string> errs, List<string> warns, out string fixedText)
        {
            if (file.EndsWith(".ks", StringComparison.OrdinalIgnoreCase)) KsScript.Validate(KsScript.KindOf(context), source, tr, errs, warns, out fixedText);
            else DataText.Validate(DataText.KindOf(file), context, source, tr, errs, warns, out fixedText);
        }

        public static bool PlaceholdersMatch(string a, string b)
        {
            Func<string, string> k = s => string.Join(" ", Placeholder.Matches(s).Cast<Match>().Select(m => m.Value).OrderBy(v => v, StringComparer.Ordinal));
            return k(a) == k(b);
        }

        static void ValidateUi(PoEntry e, Report rep, string file)
        {
            if (!e.IsTranslated) return;
            for (int i = 0; i < e.Str.Count; i++)
            {
                string src = i == 0 ? e.Id : (e.IdPlural ?? e.Id);
                if (!PlaceholdersMatch(src, e.Str[i]))
                    rep.Add(true, file + " [" + Short(e.Context) + "]", "%s/%d yer tutuculari kaynakla ayni degil -> ingilizce kullanilacak");
            }
        }

        static string Short(string s) { s = s ?? ""; s = s.Replace("\n", " "); return s.Length > 40 ? s.Substring(0, 40) + "…" : s; }

        // =================================================================== build
        public string Build(string outPath, Report rep, bool forceReencode = false)
        {
            if (!File.Exists(SourceArchive)) throw new Exception("Kaynak arsiv yok: " + SourceArchive);
            if (!Regex.IsMatch(TargetLang, "^[a-z0-9\\-]+$")) throw new Exception("hedef dil adi sadece kucuk harf, rakam ve - icermeli: " + TargetLang);
            if (outPath == null) outPath = Path.Combine(Dir, "cikti", TargetFileName);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));

            int translated = 0, total = 0;
            var outEntries = new List<Xp3OutEntry>();
            using (var x = new Xp3Reader(SourceArchive))
            {
                // Pre-build UI .po and compiled .mo files so .mo entries (which may appear before .po) get updated too.
                var uiBuilt = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in x.Entries)
                {
                    string fn = Path.GetFileName(e.Name).ToLowerInvariant();
                    if (!UiPoNames.Contains(fn)) continue;
                    var outPo = BuildGameUiPoFile(PoFile.Parse(TextCodec.Decode(x.Read(e))), Path.Combine(UiPoDir, fn), rep, ref translated, ref total);
                    uiBuilt[fn] = outPo.ToGameBytes();
                    uiBuilt[Path.ChangeExtension(fn, ".mo")] = outPo.ToMoBytes();
                }

                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in x.Entries)
                {
                    names.Add(e.Name);
                    if (Excluded.Contains(Path.GetFileNameWithoutExtension(e.Name))) continue;   // proje.ini: disla=
                    // ekler'de ayni resim baska uzantiyla varsa kaynaktaki konmaz
                    if (e.Name.StartsWith("images/", StringComparison.OrdinalIgnoreCase) && new[] { ".png", ".tlg" }.Any(u => !e.Name.EndsWith(u, StringComparison.OrdinalIgnoreCase)
                        && File.Exists(Path.Combine(ExtraDir, Path.ChangeExtension(e.Name, u).Replace('/', '\\')))) && !File.Exists(Path.Combine(ExtraDir, e.Name.Replace('/', '\\')))) continue;
                    string fname = Path.GetFileName(e.Name).ToLowerInvariant();
                    string extra = Path.Combine(ExtraDir, e.Name.Replace('/', '\\'));
                    byte[] data = null;

                    if (File.Exists(extra))
                        data = ReadExtra(extra);
                    else if (e.Name.EndsWith(".ks", StringComparison.OrdinalIgnoreCase))
                    {
                        string poPath = StoryPoPath(e.Name);
                        if (File.Exists(poPath) || forceReencode)
                        {
                            var ks = new KsScript(TextCodec.Decode(x.Read(e)));
                            var po = File.Exists(poPath) ? PoFile.Load(poPath).ByContext() : new Dictionary<string, PoEntry>();
                            int n = 0;
                            string result = ks.Apply(u =>
                            {
                                PoEntry pe; po.TryGetValue(u.Context, out pe);
                                string t = Resolve(e.Name, u.Context, u.Source, pe, rep);
                                if (t != null) n++;
                                return t;
                            }, !forceReencode && !Path.GetFileName(e.Name).StartsWith("花札"));
                            total += ks.Units.Count; translated += n;
                            data = TextCodec.EncodePlain(result);
                        }
                    }
                    else if (DataText.KindOf(e.Name) != DataKind.None)
                    {
                        string poPath = DataPoPath(e.Name);
                        var kind = DataText.KindOf(e.Name);
                        string text = TextCodec.Decode(x.Read(e));
                        var units = DataText.Parse(kind, text);
                        var po = File.Exists(poPath) ? PoFile.Load(poPath).ByContext() : new Dictionary<string, PoEntry>();
                        var seen = new HashSet<string>(); int n = 0;
                        string result = DataText.Apply(kind, text, units, u =>
                        {
                            PoEntry pe; po.TryGetValue(u.Context, out pe);
                            bool first = seen.Add(u.Context);
                            string t = Resolve(e.Name, u.Context, u.Source, pe, first ? rep : new Report());
                            if (t != null && first) n++;
                            return t;
                        });
                        total += seen.Count; translated += n;
                        if (n > 0 || forceReencode) data = TextCodec.EncodePlain(result);
                    }
                    else if (uiBuilt.ContainsKey(fname))
                        data = uiBuilt[fname];
                    else if (fname == CharaDic)
                        data = BuildGameCharaDic(TextCodec.Decode(x.Read(e)), rep, ref translated, ref total);

                    outEntries.Add(data != null ? new Xp3OutEntry { Name = e.Name, Data = data }
                                                : new Xp3OutEntry { Name = e.Name, Source = x, SourceEntry = e });
                }
                // brand-new files from ekler/
                if (Directory.Exists(ExtraDir))
                    foreach (var f in Directory.GetFiles(ExtraDir, "*", SearchOption.AllDirectories))
                    {
                        string rel = f.Substring(ExtraDir.Length + 1).Replace('\\', '/');
                        if (!names.Contains(rel)) outEntries.Add(new Xp3OutEntry { Name = rel, Data = ReadExtra(f) });
                    }

                int lastPct = -1;
                Xp3Writer.Write(outPath, outEntries, (d, t) =>
                {
                    int pct = d * 100 / t;
                    if (pct / 10 != lastPct / 10) { Console.Write("\r  yaziliyor... %" + pct + "   "); lastPct = pct; }
                }, x.Filter);
                Console.WriteLine();
            }
            Console.WriteLine(string.Format("Cevrilmis girdi: {0} / {1}  (%{2:0.0})", translated, total, total == 0 ? 0 : translated * 100.0 / total));
            return outPath;
        }

        static readonly string[] KrTextExts = { ".ks", ".dic", ".tjs", ".txt", ".fcf" };

        /// <summary>
        /// Files from ekler/. KiriKiri script/dictionary files written in a normal editor (UTF-8, maybe
        /// without BOM) are converted to UTF-16LE with BOM like the originals,
        /// since text without a BOM may be read with the wrong encoding. Everything else is copied as-is.
        /// </summary>
        static byte[] ReadExtra(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            if (!KrTextExts.Contains(Path.GetExtension(path).ToLowerInvariant()) || TextCodec.IsKrEncoded(b)) return b;
            return TextCodec.EncodePlain(TextCodec.Decode(b));
        }

        PoFile BuildGameUiPoFile(PoFile src, string trPath, Report rep, ref int translated, ref int total)
        {
            var tr = File.Exists(trPath) ? PoFile.Load(trPath).ByContext() : new Dictionary<string, PoEntry>();
            string file = Path.GetFileName(trPath);
            var outPo = new PoFile();
            foreach (var s in src.Entries)
            {
                var o = new PoEntry { Context = s.Context, Id = s.Id, IdPlural = s.IdPlural, Str = new List<string>(s.Str) };
                if (s.IsHeader)
                {
                    o.Translation = Regex.Replace(s.Translation, @"Language: [^\n]*", "Language: " + Locale.Split('_')[0]);
                }
                else if (s.Context == "locale") o.Translation = Locale;
                else if (s.Context == "language_menu_name") o.Translation = MenuName;
                else
                {
                    total++;
                    PoEntry t;
                    if (tr.TryGetValue(UiKey(s), out t) && t.IsTranslated)
                    {
                        var before = rep.Errors;
                        ValidateUi(t, rep, file);
                        if (rep.Errors == before)
                        {
                            for (int i = 0; i < o.Str.Count && i < t.Str.Count; i++) o.Str[i] = t.Str[i];
                            translated++;
                        }
                    }
                }
                outPo.Entries.Add(o);
            }
            // translated entries the source does not have (strings of newer game versions, e.g. UE 1.1.5 menus)
            var seen = new HashSet<string>(src.Entries.Where(s => !s.IsHeader).Select(s => UiKey(s)));
            foreach (var kv in tr)
            {
                var t = kv.Value;
                if (file != "translation.po") break;   // game entries there: msgid = Japanese, no context
                if (t.IsHeader || !t.IsTranslated || seen.Contains(kv.Key)) continue;
                var before = rep.Errors;
                ValidateUi(t, rep, file);
                if (rep.Errors != before) continue;
                outPo.Entries.Add(new PoEntry { Context = null, Id = t.Context, Str = new List<string>(t.Str) });
            }
            return outPo;
        }

        byte[] BuildGameCharaDic(string text, Report rep, ref int translated, ref int total)
        {
            string trPath = Path.Combine(UiPoDir, CharaPo);
            var tr = File.Exists(trPath) ? PoFile.Load(trPath).ByContext() : new Dictionary<string, PoEntry>();
            var lines = text.Replace("\r\n", "\n").Split('\n');
            int tot = 0, done = 0;
            for (int li = 0; li < lines.Length; li++)
            {
                var m = DicLine.Match(lines[li]);
                if (!m.Success) continue;
                string key = TjsUnescape(m.Groups[2].Value);
                int idx = 0;
                string list = DicStr.Replace(m.Groups[4].Value, new MatchEvaluator(sm =>
                {
                    tot++;
                    PoEntry t;
                    string val = TjsUnescape(sm.Groups[1].Value);
                    if (tr.TryGetValue(key + "|" + idx++, out t) && t.IsTranslated) { val = t.Translation; done++; }
                    return "\"" + TjsEscape(val) + "\"";
                }));
                lines[li] = m.Groups[1].Value + "\"" + m.Groups[2].Value + "\"" + m.Groups[3].Value + "[" + list + "]" + m.Groups[5].Value;
            }
            total += tot; translated += done;
            return TextCodec.EncodePlain(string.Join("\r\n", lines));
        }

        // =================================================================== check (no build)
        public void Check(Report rep)
        {
            if (!File.Exists(SourceArchive)) throw new Exception("Kaynak arsiv yok: " + SourceArchive);
            using (var x = new Xp3Reader(SourceArchive))
                foreach (var e in x.Entries)
                {
                    bool isKs = e.Name.EndsWith(".ks", StringComparison.OrdinalIgnoreCase);
                    if (!isKs && DataText.KindOf(e.Name) == DataKind.None) continue;
                    string poPath = isKs ? StoryPoPath(e.Name) : DataPoPath(e.Name);
                    if (!File.Exists(poPath)) continue;
                    var po = PoFile.Load(poPath);
                    if (!po.Messages.Any(m => m.IsTranslated)) continue;
                    var byCtx = po.ByContext();
                    string text = TextCodec.Decode(x.Read(e));
                    var units = isKs ? new KsScript(text).Units.Select(u => Tuple.Create(u.Context, u.Source))
                                     : DataText.Parse(DataText.KindOf(e.Name), text).Select(u => Tuple.Create(u.Context, u.Source)).Distinct();
                    foreach (var u in units)
                    {
                        PoEntry pe; byCtx.TryGetValue(u.Item1, out pe);
                        Resolve(e.Name, u.Item1, u.Item2, pe, rep);
                    }
                }
            foreach (var f in UiPoNames)
            {
                string p = Path.Combine(UiPoDir, f);
                if (File.Exists(p)) foreach (var e in PoFile.Load(p).Messages) ValidateUi(e, rep, f);
            }
        }

        // =================================================================== stats
        public void Stats(bool perFile)
        {
            var groups = new SortedDictionary<string, int[]>();
            int T = 0, D = 0, F = 0;
            foreach (var root in new[] { StoryPoDir, UiPoDir })
            {
                if (!Directory.Exists(root)) continue;
                foreach (var f in Directory.GetFiles(root, "*.po", SearchOption.AllDirectories).OrderBy(s => s, StringComparer.Ordinal))
                {
                    var po = PoFile.Load(f);
                    int t = 0, d = 0, fz = 0;
                    foreach (var e in po.Messages) { t++; if (e.IsTranslated) d++; else if (e.IsFuzzy) fz++; }
                    T += t; D += d; F += fz;
                    string rel = f.Substring(Path.Combine(Dir, "po").Length + 1);
                    string g = perFile ? rel : GroupName(rel);
                    int[] a;
                    if (!groups.TryGetValue(g, out a)) groups[g] = a = new int[3];
                    a[0] += t; a[1] += d; a[2] += fz;
                }
            }
            foreach (var kv in groups)
                Console.WriteLine(string.Format("{0,7:0.0}%  {1,6}/{2,-6} {3}{4}", Pct(kv.Value[1], kv.Value[0]), kv.Value[1], kv.Value[0], kv.Key,
                    kv.Value[2] > 0 ? "  (fuzzy: " + kv.Value[2] + ")" : ""));
            Console.WriteLine(new string('-', 50));
            Console.WriteLine(string.Format("{0,7:0.0}%  {1,6}/{2,-6} TOPLAM{3}", Pct(D, T), D, T, F > 0 ? "  (fuzzy: " + F + ")" : ""));
        }

        static double Pct(int a, int b) { return b == 0 ? 0 : a * 100.0 / b; }

        static string GroupName(string rel)
        {
            // hikaye\セイバールート三日目-05.po -> hikaye\セイバールート三日目
            string dir = Path.GetDirectoryName(rel);
            string n = Path.GetFileNameWithoutExtension(rel);
            if (dir.StartsWith("arayuz")) return rel;
            n = Regex.Replace(n, @"-\d+$", "");
            return Path.Combine(dir, n);
        }
    }
}
