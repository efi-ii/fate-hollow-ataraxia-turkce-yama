using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace FhaCeviri
{
    /// <summary>
    /// The "cxdec" XP3 filter used by Fate/hollow ataraxia. A direct port of the game's own xp3filter.tjs;
    /// the 4096 byte control block is read from that file instead of being copied into this tool.
    /// The cipher is a XOR keyed by the file's hash (the 'adlr' value in the index), so encoding == decoding.
    /// </summary>
    public class Cxdec
    {
        enum Op { MovVal, LoadArg, MovReg, Not, Neg, Inc, Dec, AddVal, SubVal, XorVal, AddReg, SubReg, Push, Pop, Shr, Shl, Imul, Interlace, Table }
        struct Inst { public Op Op; public uint Val; }
        class Code { public int Size; public readonly List<Inst> List = new List<Inst>(); }

        readonly uint[] ecb = new uint[1024];
        readonly Code[] codes = new Code[128];
        uint seed;

        public static Cxdec FromFilterScript(string path)
        {
            string s = TextCodec.Decode(File.ReadAllBytes(path));
            int a = s.IndexOf("tempBlock = [", StringComparison.Ordinal);
            int b = a < 0 ? -1 : s.IndexOf("];", a, StringComparison.Ordinal);
            if (b < 0) throw new InvalidDataException("xp3filter.tjs icinde sifre tablosu bulunamadi: " + path);
            var ms = Regex.Matches(s.Substring(a, b - a), "0x([0-9a-fA-F]{1,2})\\b");
            if (ms.Count != 4096) throw new InvalidDataException("sifre tablosu 4096 bayt olmali, bulunan: " + ms.Count);
            var c = new Cxdec();
            for (int i = 0; i < 4096; i++) c.ecb[i / 4] |= (uint)Convert.ToByte(ms[i].Groups[1].Value, 16) << (8 * (i % 4));
            return c;
        }

        /// <summary>
        /// Looks for xp3filter.tjs beside the archive, then in the FHA_FILTRE environment variable.
        /// Null = no filter found (the archive is treated as unencrypted).
        /// </summary>
        public static Cxdec ForArchive(string archivePath)
        {
            string p = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(archivePath)), "xp3filter.tjs");
            if (!File.Exists(p))
            {
                p = Environment.GetEnvironmentVariable("FHA_FILTRE");
                if (string.IsNullOrEmpty(p) || !File.Exists(p)) return null;
            }
            return FromFilterScript(p);
        }

        uint Rand()
        {
            uint s = seed;
            seed = unchecked(1103515245u * s + 12345u);
            return seed ^ (s << 16) ^ (s >> 16);
        }

        static bool Grow(Code c, int n) { c.Size += n; return c.Size <= 128; }
        static bool Add(Code c, int n, Op op, uint val = 0)
        {
            if (!Grow(c, n)) return false;
            c.List.Add(new Inst { Op = op, Val = val });
            return true;
        }

        bool First(Code c)
        {
            switch (Rand() % 3)
            {
                case 2: return Grow(c, 7) && Add(c, 4, Op.MovVal, ecb[Rand() & 0x3ff]);
                case 0: return Grow(c, 1) && Add(c, 4, Op.MovVal, Rand());
                default: return Add(c, 2, Op.LoadArg);
            }
        }

        bool Stage0(Code c, int stage)
        {
            if (stage-- == 1) return First(c);
            if (!((Rand() & 1) != 0 ? Stage1(c, stage) : Stage0(c, stage))) return false;
            switch (Rand() & 7)
            {
                case 0: return Add(c, 2, Op.Not);
                case 1: return Add(c, 1, Op.Dec);
                case 2: return Add(c, 2, Op.Neg);
                case 3: return Add(c, 1, Op.Inc);
                case 4: return Add(c, 13, Op.Table);
                case 5: return Add(c, 21, Op.Interlace);
                case 6: return Grow(c, 1) && Add(c, 4, Op.XorVal, Rand());
                default:
                    Op op = (Rand() & 1) != 0 ? Op.AddVal : Op.SubVal;
                    return Grow(c, 1) && Add(c, 4, op, Rand());
            }
        }

        bool Stage1(Code c, int stage)
        {
            if (stage-- == 1) return First(c);
            if (!Add(c, 1, Op.Push)) return false;
            if (!((Rand() & 1) != 0 ? Stage1(c, stage) : Stage0(c, stage))) return false;
            if (!Add(c, 2, Op.MovReg)) return false;
            if (!((Rand() & 1) != 0 ? Stage1(c, stage) : Stage0(c, stage))) return false;
            bool ok;
            switch (Rand() % 6)
            {
                case 0: ok = Add(c, 9, Op.Shr); break;
                case 1: ok = Add(c, 9, Op.Shl); break;
                case 2: ok = Add(c, 2, Op.AddReg); break;
                case 3: ok = Add(c, 2, Op.Neg) && Add(c, 2, Op.AddReg); break;
                case 4: ok = Add(c, 3, Op.Imul); break;
                default: ok = Add(c, 2, Op.SubReg); break;
            }
            return ok && Add(c, 1, Op.Pop);
        }

        Code Build(int index)
        {
            seed = (uint)index;
            Code c = null;
            for (int stage = 5; stage > 0; stage--)
            {
                c = new Code { Size = 9 };
                if (Stage1(c, stage) && c.Size + 6 <= 128) break;
            }
            return c;
        }

        static uint Run(Code c, uint arg, uint[] ecb)
        {
            uint r = 0, r2 = 0;
            var st = new Stack<uint>();
            unchecked
            {
                foreach (var i in c.List)
                    switch (i.Op)
                    {
                        case Op.MovVal: r = i.Val; break;
                        case Op.LoadArg: r = arg; break;
                        case Op.MovReg: r2 = r; break;
                        case Op.Not: r = ~r; break;
                        case Op.Neg: r = 0u - r; break;
                        case Op.Inc: r++; break;
                        case Op.Dec: r--; break;
                        case Op.AddVal: r += i.Val; break;
                        case Op.SubVal: r -= i.Val; break;
                        case Op.XorVal: r ^= i.Val; break;
                        case Op.AddReg: r += r2; break;
                        case Op.SubReg: r -= r2; break;
                        case Op.Push: st.Push(r2); break;
                        case Op.Pop: r2 = st.Pop(); break;
                        case Op.Shr: r >>= (int)(r2 & 0xF); break;
                        case Op.Shl: r <<= (int)(r2 & 0xF); break;
                        case Op.Imul: r *= r2; break;
                        case Op.Interlace: r = ((r & 0xAAAAAAAA) >> 1) | ((r & 0x55555555) << 1); break;
                        case Op.Table: r = ecb[r & 0x3FF]; break;
                    }
            }
            return r;
        }

        void Part(uint hash, byte[] buf, int from, int to)
        {
            if (to <= from) return;
            int idx = (int)(hash & 0x7f);
            var code = codes[idx] ?? (codes[idx] = Build(idx));
            uint arg = hash >> 7;
            uint a = Run(code, arg, ecb), b = Run(code, ~arg, ecb);
            byte key = (byte)a, k8 = (byte)(a >> 8), k9 = (byte)(a >> 16);
            int p1 = (int)(b >> 16), p2 = (int)(b & 0xffff);
            if (p1 == p2) p2++;
            if (key == 0) key = 1;
            if (p2 >= from && p2 < to) buf[p2] ^= k9;
            if (p1 >= from && p1 < to) buf[p1] ^= k8;
            for (int i = from; i < to; i++) buf[i] ^= key;
        }

        /// <summary>Encrypts or decrypts a whole file in place.</summary>
        public void Apply(uint hash, byte[] buf)
        {
            int boundary = Math.Min((int)(hash & 0x143) + 0x787, buf.Length);
            Part(hash, buf, 0, boundary);
            Part((hash >> 16) ^ hash, buf, boundary, buf.Length);
        }
    }
}
