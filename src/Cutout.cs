using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Windows.AI.MachineLearning;
using Windows.Storage.Streams;

/// <summary>
/// Finds the main thing in a photo, so the rest can be made see-through. The finding is done by U2-Net (small version), a 4.6 MB model
/// packed inside this program and run by Windows' own machine learning engine. The photo never leaves the computer.
/// </summary>
static class Cutout
{
    const int N = 320;          // the model always looks at a 320 x 320 picture
    const int Fine = 1024;      // the outline is then sharpened against the photo at up to this size

    /// <summary>Makes everything but the main thing see-through, in place.</summary>
    public static async Task Apply(byte[] bgra, int w, int h)
    {
        using (LearningModel model = await Wake()) using (var eye = new LearningModelSession(model, new LearningModelDevice(LearningModelDeviceKind.Cpu))) await Apply(eye, bgra, w, h);
    }

    static async Task Apply(LearningModelSession eye, byte[] bgra, int w, int h)
    {
        float[] rough = await Ask(eye, bgra, w, 0, 0, w, h);
        // Mostly unsure means there is no clear subject. Better to say so than to hand back half a photo.
        int sure = rough.Count(v => v > 0.9f), touched = rough.Count(v => v > 0.1f);
        if (sure < N * N / 500 || sure < touched * 0.4) throw new Sorry("I could not tell what the main thing in this photo is. It works best with one clear subject.");

        // A second look, closer in, gives a finer outline.
        int x0 = N, y0 = N, x1 = 0, y1 = 0; for (int i = 0; i < rough.Length; i++) if (rough[i] > 0.3f) { int x = i % N, y = i / N; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x + 1); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y + 1); }
        int mx = Math.Max(8, (x1 - x0) / 8), my = Math.Max(8, (y1 - y0) / 8); x0 = Math.Max(0, x0 - mx); y0 = Math.Max(0, y0 - my); x1 = Math.Min(N, x1 + mx); y1 = Math.Min(N, y1 + my);
        int left = x0 * w / N, top = y0 * h / N, cw = Math.Max(1, x1 * w / N - left), ch = Math.Max(1, y1 * h / N - top);
        float[] close = await Ask(eye, bgra, w, left, top, cw, ch);
        if (close.Sum() * (x1 - x0) * (y1 - y0) / (N * N) < rough.Sum() * 0.7f) { close = rough; left = top = 0; cw = w; ch = h; }   // it lost part of the subject

        // Guided filter in colour (He, Sun, Tang): pull the soft outline onto the real edges in the photo.
        double k = Math.Min(1, Fine / (double)Math.Max(cw, ch)); int fw = Math.Max(1, (int)(cw * k)), fh = Math.Max(1, (int)(ch * k)), r = Math.Max(2, Math.Max(fw, fh) / 128), n = fw * fh;
        Func<float[], float[]> mean = m => Blur(m, fw, fh, r);
        var mask = new float[n]; Parallel.For(0, fh, y => { for (int x = 0; x < fw; x++) mask[y * fw + x] = Between(close, N, N, (x + 0.5f) * N / fw - 0.5f, (y + 0.5f) * N / fh - 0.5f); });
        var c = new float[3][]; for (int i = 0; i < 3; i++) { c[i] = Shrink(bgra, w, left, top, cw, ch, fw, fh, i); for (int j = 0; j < n; j++) c[i][j] /= 255; }
        float[] mp = mean(mask), bb = mean(Times(c[0], c[0])), bg = mean(Times(c[0], c[1])), br = mean(Times(c[0], c[2])), gg = mean(Times(c[1], c[1])), gr = mean(Times(c[1], c[2])), rr = mean(Times(c[2], c[2]));
        float[][] mc = c.Select(mean).ToArray(), cp = c.Select(x => mean(Times(x, mask))).ToArray(), a = { new float[n], new float[n], new float[n] }; var rest = new float[n];
        const double e = 0.0002;
        for (int i = 0; i < n; i++)
        {
            double m0 = mc[0][i], m1 = mc[1][i], m2 = mc[2][i], s00 = bb[i] - m0 * m0 + e, s01 = bg[i] - m0 * m1, s02 = br[i] - m0 * m2, s11 = gg[i] - m1 * m1 + e, s12 = gr[i] - m1 * m2, s22 = rr[i] - m2 * m2 + e;
            double p0 = cp[0][i] - m0 * mp[i], p1 = cp[1][i] - m1 * mp[i], p2 = cp[2][i] - m2 * mp[i];
            double i00 = s11 * s22 - s12 * s12, i01 = s02 * s12 - s01 * s22, i02 = s01 * s12 - s02 * s11, i11 = s00 * s22 - s02 * s02, i12 = s01 * s02 - s00 * s12, i22 = s00 * s11 - s01 * s01, det = s00 * i00 + s01 * i01 + s02 * i02;
            double a0 = (i00 * p0 + i01 * p1 + i02 * p2) / det, a1 = (i01 * p0 + i11 * p1 + i12 * p2) / det, a2 = (i02 * p0 + i12 * p1 + i22 * p2) / det;
            a[0][i] = (float)a0; a[1][i] = (float)a1; a[2][i] = (float)a2; rest[i] = (float)(mp[i] - a0 * m0 - a1 * m1 - a2 * m2);
        }
        a = a.Select(mean).ToArray(); rest = mean(rest);

        // The subject's own colour near every edge, taken only from where it is certainly solid.
        var solid = new float[n]; for (int i = 0; i < n; i++) solid[i] = mask[i] > 0.9f && a[0][i] * c[0][i] + a[1][i] * c[1][i] + a[2][i] * c[2][i] + rest[i] > 0.95f ? 1 : 0;
        int far = r * 2; float[] near = Blur(solid, fw, fh, far); float[][] own = c.Select(x => Blur(Times(x, solid), fw, fh, far)).ToArray();

        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                int o = (y * w + x) * 4; if (x < left || y < top || x >= left + cw || y >= top + ch) { bgra[o + 3] = 0; continue; }
                float fx = (x - left + 0.5f) * fw / cw - 0.5f, fy = (y - top + 0.5f) * fh / ch - 0.5f, v = Between(rest, fw, fh, fx, fy);
                for (int i = 0; i < 3; i++) v += Between(a[i], fw, fh, fx, fy) * bgra[o + i] / 255;
                v = Math.Max(0, Math.Min(1, (v - 0.2f) / 0.65f));
                if (v > 0 && v < 1) { float near1 = Between(near, fw, fh, fx, fy); if (near1 > 0.02f) for (int i = 0; i < 3; i++) bgra[o + i] = (byte)Math.Max(0, Math.Min(255, bgra[o + i] * v + Between(own[i], fw, fh, fx, fy) / near1 * 255 * (1 - v))); }
                bgra[o + 3] = (byte)(bgra[o + 3] * v);
            }
        });
    }

    static async Task<float[]> Ask(LearningModelSession eye, byte[] bgra, int stride, int left, int top, int w, int h)
    {
        var o = new float[3 * N * N]; float[][] c = new[] { 2, 1, 0 }.Select(i => Shrink(bgra, stride, left, top, w, h, N, N, i)).ToArray();
        float most = Math.Max(1e-6f, c.Max(x => x.Max())); float[] mean = { 0.485f, 0.456f, 0.406f }, spread = { 0.229f, 0.224f, 0.225f };
        for (int n = 0; n < 3; n++) for (int i = 0; i < N * N; i++) o[n * N * N + i] = (c[n][i] / most - mean[n]) / spread[n];

        using (TensorFloat picture = TensorFloat.CreateFromArray(new long[] { 1, 3, N, N }, o))
        {
            var ask = new LearningModelBinding(eye); ask.Bind(eye.Model.InputFeatures[0].Name, picture);
            using (var answer = (TensorFloat)(await eye.EvaluateAsync(ask, "")).Outputs[eye.Model.OutputFeatures[0].Name]) return answer.GetAsVectorView().ToArray();
        }
    }

    static async Task<LearningModel> Wake()
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("u2netp.onnx")) using (var m = new MemoryStream()) using (var ram = new InMemoryRandomAccessStream()) using (var write = new DataWriter(ram.GetOutputStreamAt(0)))
        {
            s.CopyTo(m); write.WriteBytes(m.ToArray()); await write.StoreAsync();
            return await LearningModel.LoadFromStreamAsync(RandomAccessStreamReference.CreateFromStream(ram));
        }
    }

    static float[] Times(float[] a, float[] b) { var o = new float[a.Length]; for (int i = 0; i < o.Length; i++) o[i] = a[i] * b[i]; return o; }

    // One colour of a piece of the photo at a new size, each new pixel the average of the ones it covers.
    static float[] Shrink(byte[] p, int stride, int left, int top, int w, int h, int tw, int th, int colour)
    {
        var o = new float[tw * th];
        Parallel.For(0, th, y =>
        {
            int y0 = (int)((long)y * h / th), y1 = Math.Max(y0 + 1, (int)((long)(y + 1) * h / th));
            for (int x = 0; x < tw; x++)
            {
                int x0 = (int)((long)x * w / tw), x1 = Math.Max(x0 + 1, (int)((long)(x + 1) * w / tw)); long sum = 0;
                for (int yy = y0; yy < y1; yy++) for (int xx = x0; xx < x1; xx++) sum += p[((top + yy) * stride + left + xx) * 4 + colour];
                o[y * tw + x] = sum / (float)((y1 - y0) * (x1 - x0));
            }
        });
        return o;
    }

    static float Between(float[] m, int w, int h, float x, float y)
    {
        x = Math.Max(0, Math.Min(w - 1, x)); y = Math.Max(0, Math.Min(h - 1, y)); int x0 = (int)x, y0 = (int)y, x1 = Math.Min(w - 1, x0 + 1), y1 = Math.Min(h - 1, y0 + 1); float fx = x - x0, fy = y - y0;
        return (m[y0 * w + x0] * (1 - fx) + m[y0 * w + x1] * fx) * (1 - fy) + (m[y1 * w + x0] * (1 - fx) + m[y1 * w + x1] * fx) * fy;
    }

    // The average of the square around every pixel, by running sums, first along the rows and then down the columns.
    static float[] Blur(float[] m, int w, int h, int r)
    {
        var half = new float[m.Length]; var o = new float[m.Length];
        Parallel.For(0, h, y => { double s = 0; int n = 0; for (int x = -r; x < w; x++) { if (x + r < w) { s += m[y * w + x + r]; n++; } if (x - r - 1 >= 0) { s -= m[y * w + x - r - 1]; n--; } if (x >= 0) half[y * w + x] = (float)(s / n); } });
        Parallel.For(0, w, x => { double s = 0; int n = 0; for (int y = -r; y < h; y++) { if (y + r < h) { s += half[(y + r) * w + x]; n++; } if (y - r - 1 >= 0) { s -= half[(y - r - 1) * w + x]; n--; } if (y >= 0) o[y * w + x] = (float)(s / n); } });
        return o;
    }
}
