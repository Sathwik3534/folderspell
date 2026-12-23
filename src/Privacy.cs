using System;
using System.IO;
using System.Linq;
using System.Text;

/// <summary>Takes the hidden details out of a JPEG or PNG without touching a single pixel.</summary>
public static class Privacy
{
    // Keeps only what is needed to show the picture. Everything else goes, whatever it is: location, camera, dates, edits, embedded previews
    // and anything stuck on after the end of the picture (phones hide a short video there).
    public static byte[] Jpeg(byte[] b)
    {
        if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8) throw new Sorry("This does not look like a real JPG photo.");
        var o = new MemoryStream(); int turn = 1, p = 2;
        while (true)
        {
            while (p + 1 < b.Length && b[p] == 0xFF && b[p + 1] == 0xFF) p++;
            if (p + 4 > b.Length || b[p] != 0xFF) { if (p + 2 <= b.Length && b[p] == 0xFF && b[p + 1] == 0xD9) break; throw new Sorry("This photo is damaged, so I could not be sure the location was gone."); }
            int m = b[p + 1];
            if (m == 0xD9) break;
            int len = (b[p + 2] << 8) | b[p + 3], next = p + 2 + len;
            if (len < 2 || next > b.Length) throw new Sorry("This photo is damaged, so I could not be sure the location was gone.");
            if (m == 0xE1 && Starts(b, p + 4, "Exif\0\0")) turn = Turn(b, p + 10, next);
            bool extra = (m >= 0xE0 && m <= 0xEF) || m == 0xFE;
            bool needed = (m == 0xE0 && Starts(b, p + 4, "JFIF\0")) || (m == 0xE2 && Starts(b, p + 4, "ICC_PROFILE\0")) || (m == 0xEE && Starts(b, p + 4, "Adobe"));
            if (!extra || needed) o.Write(b, p, next - p);
            p = next;
            if (m != 0xDA) continue;
            int q = p; while (q + 1 < b.Length && (b[q] != 0xFF || b[q + 1] == 0 || (b[q + 1] >= 0xD0 && b[q + 1] <= 0xD7))) q++;
            o.Write(b, p, q - p); p = q;
        }
        o.WriteByte(0xFF); o.WriteByte(0xD9);
        // The one detail that stays: which way up the photo is.
        byte[] head = { 0xFF, 0xD8, 0xFF, 0xE1, 0, 0x22, 0x45, 0x78, 0x69, 0x66, 0, 0, 0x4D, 0x4D, 0, 0x2A, 0, 0, 0, 8, 0, 1, 1, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)turn, 0, 0, 0, 0, 0, 0 };
        return head.Take(turn == 1 ? 2 : head.Length).Concat(o.ToArray()).ToArray();
    }

    public static byte[] Png(byte[] b)
    {
        string[] needed = { "IHDR", "PLTE", "IDAT", "IEND", "tRNS", "gAMA", "cHRM", "sRGB", "iCCP", "cICP", "sBIT", "bKGD", "pHYs", "acTL", "fcTL", "fdAT" };
        if (b.Length < 8 || !Starts(b, 1, "PNG")) throw new Sorry("This does not look like a real PNG picture.");
        var o = new MemoryStream(); o.Write(b, 0, 8);
        for (int p = 8; ;)
        {
            if (p + 12 > b.Length) throw new Sorry("This picture is damaged, so I could not be sure the hidden details were gone.");
            long len = ((long)b[p] << 24) | ((long)b[p + 1] << 16) | ((long)b[p + 2] << 8) | b[p + 3];
            if (p + 12 + len > b.Length) throw new Sorry("This picture is damaged, so I could not be sure the hidden details were gone.");
            string type = Encoding.ASCII.GetString(b, p + 4, 4);
            if (needed.Contains(type)) o.Write(b, p, (int)len + 12);
            if (type == "IEND") return o.ToArray();
            p += (int)len + 12;
        }
    }

    static bool Starts(byte[] b, int at, string s) { return at + s.Length <= b.Length && Encoding.ASCII.GetString(b, at, s.Length) == s; }

    static int Turn(byte[] b, int t, int end)
    {
        if (t + 8 > end) return 1;
        bool big = b[t] == 'M';
        Func<int, int, int> read = (at, n) => { int v = 0; for (int i = 0; i < n; i++) v |= b[at + i] << (8 * (big ? n - 1 - i : i)); return v; };
        int dir = read(t + 4, 4); if (dir < 8 || t + (long)dir + 2 > end) return 1;
        int count = read(t + dir, 2);
        for (int i = 0; i < count; i++)
        {
            int e = t + dir + 2 + i * 12; if (e + 12 > end) return 1;
            if (read(e, 2) == 0x112) { int v = read(e + 8, 2); return v >= 1 && v <= 8 ? v : 1; }
        }
        return 1;
    }
}
