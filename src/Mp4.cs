using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

/// <summary>
/// Rebuilds an MP4 or MOV with nothing in it but the picture and, if wanted, the sound. Both are copied as they are, so no quality is lost
/// and a long video takes seconds. Whatever is left out is really gone from the file: location, notes, and hidden tracks.
/// </summary>
static class Mp4
{
    sealed class Box
    {
        public string Type; public byte[] Data; public List<Box> Kids;
        public Box Kid(string type) { return Kids == null ? null : Kids.FirstOrDefault(k => k.Type == type); }
        public Box At(params string[] path) { Box b = this; foreach (string p in path) { b = b.Kid(p); if (b == null) return null; } return b; }
        public long Size { get { return 8 + (Kids == null ? Data.Length : Kids.Sum(k => k.Size)); } }
        public void Write(Stream s) { Put(s, (uint)Size); s.Write(Encoding.GetEncoding(28591).GetBytes(Type), 0, 4); if (Kids == null) s.Write(Data, 0, Data.Length); else foreach (Box k in Kids) k.Write(s); }
    }
    sealed class Chunk { public Box Offsets; public int Index; public long From, Length; }

    static readonly string[] Holders = { "moov", "trak", "mdia", "minf", "stbl" };
    static readonly Dictionary<string, string[]> Keep = new Dictionary<string, string[]> {
        { "moov", new[] { "mvhd", "trak" } }, { "trak", new[] { "tkhd", "edts", "mdia", "tapt" } }, { "mdia", new[] { "mdhd", "hdlr", "minf" } },
        { "minf", new[] { "vmhd", "smhd", "hdlr", "dinf", "stbl" } }, { "stbl", new[] { "stsd", "stts", "ctts", "cslg", "stss", "stsc", "stsz", "stco", "co64", "sdtp", "sbgp", "sgpd" } } };

    /// <summary>False when the file is not a plain MP4 or MOV; nothing useful was written and it has to be done another way.</summary>
    public static bool Rebuild(string from, string to, bool sound, bool forgetDates)
    {
        using (var f = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            byte[] ftyp = null; Box moov = null;
            for (long p = 0; p + 8 <= f.Length;)
            {
                byte[] h = Read(f, p, (int)Math.Min(16, f.Length - p)); long len = U32(h, 0), head = 8; string type = Name(h, 4);
                if (len == 1 && h.Length == 16) { len = (U32(h, 8) << 32) | U32(h, 12); head = 16; } else if (len == 0) len = f.Length - p;
                if (len < head || p + len > f.Length) return false;
                if (type == "moof" || (type == "moov" && len > 300000000)) return false;
                if (type == "ftyp") ftyp = Read(f, p, (int)len);
                if (type == "moov") moov = Parse("moov", Read(f, p + head, (int)(len - head)));
                p += len;
            }
            if (moov == null || moov.Kid("mvhd") == null) return false;

            moov.Kids.RemoveAll(k => k.Type == "trak" && !Wanted(k, sound));
            if (!moov.Kids.Any(k => k.Type == "trak" && Handler(k) == "vide")) return false;
            var chunks = new List<Chunk>();
            foreach (Box t in moov.Kids.Where(k => k.Type == "trak")) if (!Chunks(t, f.Length, chunks)) return false;
            chunks.Sort((a, b) => a.From.CompareTo(b.From));
            Tidy(moov, forgetDates);

            long total = chunks.Sum(c => c.Length); bool wide = total > 4000000000L;
            foreach (Box o in chunks.Select(c => c.Offsets).Distinct()) { int n = (int)U32(o.Data, 4); o.Type = wide ? "co64" : "stco"; o.Data = new byte[8 + n * (wide ? 8 : 4)]; Set(o.Data, 4, n, 4); }
            long at = (ftyp == null ? 0 : ftyp.Length) + moov.Size + (wide ? 16 : 8);
            foreach (Chunk c in chunks) { Set(c.Offsets.Data, 8 + c.Index * (wide ? 8 : 4), at, wide ? 8 : 4); at += c.Length; }

            using (var o = new FileStream(to, FileMode.Create, FileAccess.Write))
            {
                if (ftyp != null) o.Write(ftyp, 0, ftyp.Length);
                moov.Write(o);
                Put(o, wide ? 1 : (uint)(total + 8)); o.Write(Encoding.ASCII.GetBytes("mdat"), 0, 4); if (wide) { var big = new byte[8]; Set(big, 0, total + 16, 8); o.Write(big, 0, 8); }
                var buf = new byte[1 << 20];
                foreach (Chunk c in chunks)
                {
                    f.Position = c.From;
                    for (long left = c.Length; left > 0;) { int n = f.Read(buf, 0, (int)Math.Min(buf.Length, left)); if (n == 0) return false; o.Write(buf, 0, n); left -= n; }
                }
            }
            return true;
        }
    }

    static Box Parse(string type, byte[] data)
    {
        var b = new Box { Type = type, Kids = new List<Box>() };
        for (long p = 0; p + 8 <= data.Length;)
        {
            long len = U32(data, (int)p); string kid = Name(data, (int)p + 4);
            if (len < 8 || p + len > data.Length) break;
            if (kid == "mvex") return new Box { Type = type, Kids = new List<Box>() };   // comes in fragments: not a plain file
            var inner = new byte[len - 8]; Array.Copy(data, p + 8, inner, 0, inner.Length);
            if (Keep[type].Contains(kid)) b.Kids.Add(Holders.Contains(kid) ? Parse(kid, inner) : new Box { Type = kid, Data = inner });
            p += len;
        }
        return b;
    }

    static string Handler(Box trak) { Box h = trak.At("mdia", "hdlr"); return h == null || h.Data.Length < 12 ? "" : Name(h.Data, 8); }
    static bool Wanted(Box trak, bool sound) { string h = Handler(trak); return h == "vide" || (sound && h == "soun"); }

    // Where each piece of this track sits in the original file.
    static bool Chunks(Box trak, long fileLength, List<Chunk> all)
    {
        Box table = trak.At("mdia", "minf", "stbl"); if (table == null) return false;
        Box sizes = table.Kid("stsz"), runs = table.Kid("stsc"), offsets = table.Kid("stco") ?? table.Kid("co64");
        if (sizes == null || runs == null || offsets == null || sizes.Data.Length < 12 || runs.Data.Length < 8 || offsets.Data.Length < 8) return false;
        long same = U32(sizes.Data, 4), samples = U32(sizes.Data, 8), count = U32(offsets.Data, 4), groups = U32(runs.Data, 4); int step = offsets.Type == "co64" ? 8 : 4;
        if (same != 0 && Handler(trak) == "soun") return false;   // old-style raw sound, where these numbers mean something else
        if ((same == 0 && sizes.Data.Length < 12 + samples * 4) || offsets.Data.Length < 8 + count * step || runs.Data.Length < 8 + groups * 12) return false;
        long sample = 0; int g = 0;
        for (int c = 0; c < count; c++)
        {
            while (g + 1 < groups && U32(runs.Data, 8 + (g + 1) * 12) <= c + 1) g++;
            long per = groups == 0 ? 0 : U32(runs.Data, 8 + g * 12 + 4), length = 0;
            for (long i = 0; i < per && sample < samples; i++, sample++) length += same != 0 ? same : U32(sizes.Data, (int)(12 + sample * 4));
            long from = step == 8 ? (U32(offsets.Data, 8 + c * 8) << 32) | U32(offsets.Data, 12 + c * 8) : U32(offsets.Data, 8 + c * 4);
            if (from + length > fileLength) return false;
            all.Add(new Chunk { Offsets = offsets, Index = c, From = from, Length = length });
        }
        return sample == samples;
    }

    // The film is now as long as its longest remaining track. Filming dates go too when asked.
    static void Tidy(Box moov, bool forgetDates)
    {
        long longest = 0;
        foreach (Box t in moov.Kids.Where(k => k.Type == "trak"))
        {
            byte[] k = t.Kid("tkhd").Data; bool big = k[0] == 1; long d = big ? (U32(k, 28) << 32) | U32(k, 32) : U32(k, 20); if (d > longest) longest = d;
            if (forgetDates) { Array.Clear(k, 4, big ? 16 : 8); byte[] m = t.At("mdia", "mdhd").Data; Array.Clear(m, 4, m[0] == 1 ? 16 : 8); }
        }
        byte[] v = moov.Kid("mvhd").Data; bool wide = v[0] == 1; Set(v, wide ? 24 : 16, longest, wide ? 8 : 4);
        if (forgetDates) Array.Clear(v, 4, wide ? 16 : 8);
    }

    /// <summary>An MP4 says how many ticks make a second. Raise that number and the same pictures simply play faster.</summary>
    public static void Hurry(string file, double by)
    {
        using (var s = new FileStream(file, FileMode.Open, FileAccess.ReadWrite)) Hurry(s, 0, s.Length, by);
    }
    static void Hurry(FileStream s, long from, long to, double by)
    {
        for (long p = from; p + 8 <= to;)
        {
            byte[] h = Read(s, p, 8); long len = U32(h, 0); string type = Name(h, 4); if (len < 8) return;
            if (type == "moov" || type == "trak" || type == "mdia") Hurry(s, p + 8, p + len, by);
            if (type == "mvhd" || type == "mdhd") { long at = p + 8 + (Read(s, p + 8, 1)[0] == 1 ? 20 : 12); var n = new byte[4]; Set(n, 0, (long)Math.Round(U32(Read(s, at, 4), 0) * by), 4); s.Position = at; s.Write(n, 0, 4); }
            p += len;
        }
    }

    static byte[] Read(Stream s, long at, int n) { var b = new byte[n]; s.Position = at; int have = 0; while (have < n) { int r = s.Read(b, have, n - have); if (r == 0) throw new EndOfStreamException(); have += r; } return b; }
    static long U32(byte[] b, int i) { return ((long)b[i] << 24) | ((long)b[i + 1] << 16) | ((long)b[i + 2] << 8) | b[i + 3]; }
    static void Set(byte[] b, int at, long v, int n) { for (int i = 0; i < n; i++) b[at + i] = (byte)(v >> (8 * (n - 1 - i))); }
    static void Put(Stream s, uint v) { var b = new byte[4]; Set(b, 0, v, 4); s.Write(b, 0, 4); }
    static string Name(byte[] b, int i) { return Encoding.GetEncoding(28591).GetString(b, i, 4); }
}
