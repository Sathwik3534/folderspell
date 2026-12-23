using System;
using System.IO;

/// <summary>Plays sound faster or slower without changing the pitch, so a lecture at 2x does not turn into chipmunks.</summary>
public static class Stretch
{
    // Reads a 16-bit WAV in small pieces, so a three-hour recording needs no more memory than a short one.
    public static void Wav(string input, string output, double speed)
    {
        using (var src = new BinaryReader(File.OpenRead(input)))
        using (var dst = new BinaryWriter(File.Create(output)))
        {
            int channels = 2, rate = 44100; long left = 0;
            src.ReadBytes(12);
            while (true)
            {
                string id = new string(src.ReadChars(4)); uint len = src.ReadUInt32();
                if (id == "data") { left = Math.Min(len, src.BaseStream.Length - src.BaseStream.Position); break; }
                byte[] chunk = src.ReadBytes((int)(len + (len & 1)));
                if (id == "fmt ") { channels = BitConverter.ToInt16(chunk, 2); rate = BitConverter.ToInt32(chunk, 4); if (BitConverter.ToInt16(chunk, 14) != 16) throw new InvalidDataException("not 16-bit sound"); }
            }
            Header(dst, channels, rate, 0);

            int piece = rate * 60 / 1000, overlap = rate * 10 / 1000, seek = rate * 15 / 1000;   // 60, 10 and 15 thousandths of a second
            int need = (piece + seek) * channels, have = 0;
            double step = (piece - overlap) * speed, carry = 0;
            var buf = new short[need]; short[] tail = null; long written = 0;
            while (true)
            {
                have += Fill(src, buf, have, need, ref left);
                if (have < need) break;
                int at = tail == null ? 0 : Best(buf, tail, channels, overlap, seek);
                var bytes = new byte[(piece - overlap) * channels * 2];
                for (int i = 0; i < bytes.Length / 2; i++)
                {
                    int v = buf[at * channels + i];
                    if (tail != null && i < tail.Length) { double mix = (double)(i / channels) / overlap; v = (int)(tail[i] * (1 - mix) + v * mix); }
                    bytes[i * 2] = (byte)v; bytes[i * 2 + 1] = (byte)(v >> 8);
                }
                dst.Write(bytes); written += bytes.Length;
                tail = new short[overlap * channels];
                Array.Copy(buf, (at + piece - overlap) * channels, tail, 0, tail.Length);

                carry += step; int move = (int)carry; carry -= move; move *= channels;
                if (move >= have) { Skip(src, move - have, ref left); have = 0; }
                else { Array.Copy(buf, move, buf, 0, have - move); have -= move; }
            }
            dst.Seek(0, SeekOrigin.Begin); Header(dst, channels, rate, (uint)Math.Min(written, uint.MaxValue - 36));
        }
    }

    // Where the waves line up best with the end of the last piece, so the join cannot be heard.
    static int Best(short[] buf, short[] tail, int channels, int overlap, int seek)
    {
        int best = 0; double top = double.MinValue;
        for (int at = 0; at < seek; at += 2)
        {
            double sum = 0, power = 1;
            for (int i = 0; i < overlap; i += 2) { double a = buf[(at + i) * channels]; sum += a * tail[i * channels]; power += a * a; }
            double score = sum / Math.Sqrt(power);
            if (score > top) { top = score; best = at; }
        }
        return best;
    }

    static int Fill(BinaryReader src, short[] buf, int from, int to, ref long left)
    {
        byte[] raw = src.ReadBytes((int)Math.Min((to - from) * 2L, left)); left -= raw.Length;
        Buffer.BlockCopy(raw, 0, buf, from * 2, raw.Length / 2 * 2);
        return raw.Length / 2;
    }

    static void Skip(BinaryReader src, int samples, ref long left)
    {
        long n = Math.Min(samples * 2L, left); src.BaseStream.Seek(n, SeekOrigin.Current); left -= n;
    }

    static void Header(BinaryWriter w, int channels, int rate, uint data)
    {
        w.Write("RIFF".ToCharArray()); w.Write(data + 36); w.Write("WAVEfmt ".ToCharArray()); w.Write(16);
        w.Write((short)1); w.Write((short)channels); w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
        w.Write("data".ToCharArray()); w.Write(data);
    }
}
