using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Media.Editing;
using Windows.Media.Effects;
using Windows.Media.MediaProperties;
using Windows.Media.Ocr;
using Windows.Media.Transcoding;
using Windows.Storage;
using Windows.Storage.Streams;

/// <summary>Something could not be done. The message is shown to the person as it is, so it is written for them.</summary>
public sealed class Sorry : Exception { public Sorry(string words) : base(words) { } }

public enum Kind { Other, Video, Sound, Photo, Pdf }

/// <summary>Does one job on one file with what Windows already has built in. Only ever reads the file it is given.</summary>
public static class Work
{
    static readonly Dictionary<string, Kind> Kinds = new Dictionary<string, Kind>();
    static Work()
    {
        foreach (string e in "mp4 mov m4v mkv webm avi wmv 3gp".Split(' ')) Kinds["." + e] = Kind.Video;
        foreach (string e in "mp3 wav m4a aac flac wma ogg opus".Split(' ')) Kinds["." + e] = Kind.Sound;
        foreach (string e in "jpg jpeg png heic heif webp bmp tif tiff avif".Split(' ')) Kinds["." + e] = Kind.Photo;
        Kinds[".pdf"] = Kind.Pdf;
    }

    public static Kind KindOf(string path) { Kind k; return Kinds.TryGetValue(Path.GetExtension(path).ToLowerInvariant(), out k) ? k : Kind.Other; }

    /// <summary>Runs the spells one after another. Everything is written inside workDir; the finished file's path comes back.</summary>
    public static async Task<string> Run(string input, List<Spell> spells, string workDir)
    {
        string now = input;
        for (int i = 0; i < spells.Count; i++) now = await One(now, spells[i], Path.Combine(workDir, "step" + i));
        return now;
    }

    static async Task<string> One(string f, Spell s, string stem)
    {
        Kind k = KindOf(f); string ext = Path.GetExtension(f).ToLowerInvariant();
        if (k == Kind.Other) throw new Sorry("I don't know this kind of file" + (ext == "" ? "." : " (" + ext + ")."));
        switch (s.Does)
        {
            case "shrink":
                if (k == Kind.Video) return await ShrinkVideo(f, s, stem);
                if (k == Kind.Sound) return await ShrinkSound(f, s, stem + ".mp3");
                return k == Kind.Photo ? await ShrinkPhoto(f, s, stem) : await ShrinkPdf(f, s, stem + ".pdf");
            case "audio":
                Need(k, s, Kind.Video, Kind.Sound);
                await Transcode(f, stem + ".mp3", MediaEncodingProfile.CreateMp3(AudioEncodingQuality.High)); return stem + ".mp3";
            case "mute": Need(k, s, Kind.Video); return await Mute(f, stem + ".mp4");
            case "gif": Need(k, s, Kind.Video); return await Gif(f, stem + ".gif");
            case "speed": Need(k, s, Kind.Video, Kind.Sound); return k == Kind.Video ? await SpeedVideo(f, s.By, stem) : await SpeedSound(f, s.By, stem);
            case "vertical":
                Need(k, s, Kind.Video, Kind.Photo);
                return k == Kind.Video ? await TallVideo(f, stem + ".mp4") : await SavePhoto((await Load(f, 0)).Tall(), ext, stem, 0.92);
            case "gray": Need(k, s, Kind.Photo); return await SavePhoto((await Load(f, 0)).Gray(), ext, stem, 0.92);
            case "jpg": Need(k, s, Kind.Photo); if (ext == ".jpg" || ext == ".jpeg") return Copy(f, stem + ".jpg"); return await SavePhoto(await Load(f, 0), ".jpg", stem, 0.92);
            case "png": Need(k, s, Kind.Photo); if (ext == ".png") return Copy(f, stem + ".png"); return await SavePhoto(await Load(f, 0), ".png", stem, 1);
            case "text": Need(k, s, Kind.Photo, Kind.Pdf); return await ReadText(f, stem + ".txt");
            case "pdf": Need(k, s, Kind.Photo); await Join(new List<string> { f }, stem + ".pdf"); return stem + ".pdf";
            case "private": Need(k, s, Kind.Photo, Kind.Video); return await Private(f, ext, stem);
            case "cutout": Need(k, s, Kind.Photo); return await CutOut(f, s, stem);
            default: throw new Sorry("I understand \"" + s.Says + "\", but I can't do it yet.");
        }
    }

    static void Need(Kind have, Spell s, params Kind[] works)
    {
        if (works.Contains(have)) return;
        Func<Kind, string> many = k => k == Kind.Pdf ? "PDFs" : k == Kind.Sound ? "sound files" : k.ToString().ToLowerInvariant() + "s";
        throw new Sorry("This folder will " + s.Says + ". That works on " + string.Join(" and ", works.Select(many)) + ", and this is a " + (have == Kind.Pdf ? "PDF" : have == Kind.Sound ? "sound file" : have.ToString().ToLowerInvariant()) + ".");
    }

    static string Copy(string from, string to) { File.Copy(from, to); File.SetAttributes(to, System.IO.FileAttributes.Normal); return to; }
    static long Size(string f) { return new FileInfo(f).Length; }
    static async Task<StorageFile> Open(string f) { return await StorageFile.GetFileFromPathAsync(f); }
    static async Task<StorageFile> New(string f)
    {
        StorageFolder dir = await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(f));
        return await dir.CreateFileAsync(Path.GetFileName(f), CreationCollisionOption.ReplaceExisting);
    }

    // ---- video and sound ----

    sealed class Film
    {
        public uint W, H; public double Seconds, Fps; public bool Sound, Upright;   // W and H as stored; phones store upright films lying down
        public double Wide { get { return Upright ? H : W; } }
        public double High { get { return Upright ? W : H; } }
    }

    static async Task<Film> Look(string f)
    {
        StorageFile file = await Open(f); var film = new Film();
        MediaEncodingProfile p;
        try { p = await MediaEncodingProfile.CreateFromFileAsync(file); }
        catch (UnauthorizedAccessException) { throw; }
        catch (Exception) { throw new Sorry(CannotOpen); }
        var v = await file.Properties.GetVideoPropertiesAsync();
        film.Seconds = v.Duration.TotalSeconds;
        if (p.Video == null || p.Video.Width == 0) throw new Sorry(CannotOpen);
        film.W = v.Width > 0 ? v.Width : p.Video.Width; film.H = v.Height > 0 ? v.Height : p.Video.Height; film.Sound = p.Audio != null && p.Audio.SampleRate > 0;
        var r = p.Video.FrameRate; film.Fps = r.Denominator == 0 || r.Numerator == 0 ? 30 : (double)r.Numerator / r.Denominator;
        if (f.EndsWith(".mkv", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".webm", StringComparison.OrdinalIgnoreCase)) film.Fps *= 2;   // Windows reports half the real number for these
        film.Upright = v.Orientation == Windows.Storage.FileProperties.VideoOrientation.Rotate90 || v.Orientation == Windows.Storage.FileProperties.VideoOrientation.Rotate270;
        if (film.Seconds <= 0) throw new Sorry("I could not tell how long this video is, so it may be damaged.");
        return film;
    }

    const string CannotOpen = "Windows cannot open this video. If it plays nowhere else either, it may be damaged. If it came from a phone, the \"HEVC Video Extensions\" add-on from the Microsoft Store usually fixes it.";

    static async Task Transcode(string from, string to, MediaEncodingProfile p, Action<MediaTranscoder> set = null)
    {
        var t = new MediaTranscoder(); if (set != null) set(t);
        PrepareTranscodeResult ready;
        try { ready = await t.PrepareFileTranscodeAsync(await Open(from), await New(to), p); }
        catch (UnauthorizedAccessException) { throw; }
        catch (Exception e) { if (p.Video == null) throw new Sorry("There is no sound in this file that Windows can read."); throw new Sorry(CannotOpen + " (" + e.Message.Trim() + ")"); }
        if (!ready.CanTranscode) throw new Sorry(p.Video == null ? "There is no sound in this file that Windows can read." : CannotOpen);
        await ready.TranscodeAsync();
        if (Size(to) == 0) throw new Sorry("Windows gave back an empty file, so I threw it away.");
    }

    static MediaEncodingProfile Mp4Profile(Film f, double w, double h, double bits, double fps, bool sound, uint soundBits = 128000)
    {
        var p = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
        p.Video.Width = Even(w); p.Video.Height = Even(h); p.Video.Bitrate = (uint)Math.Max(80000, Math.Min(bits, 60e6));
        p.Video.FrameRate.Numerator = (uint)Math.Round(fps * 1000); p.Video.FrameRate.Denominator = 1000;
        if (sound) p.Audio.Bitrate = soundBits; else p.Audio = null;
        return p;
    }
    static string Long(double seconds) { return seconds < 100 ? Math.Max(1, Math.Floor(seconds)) + " seconds" : Math.Floor(seconds / 60) + " minutes"; }
    static uint Even(double n) { return (uint)Math.Max(2, Math.Round(n / 2) * 2); }

    static async Task<string> ShrinkVideo(string f, Spell s, string stem)
    {
        long size = Size(f); double limit = s.Mb * 1e6;
        if (limit > 0 && size <= limit) return Copy(f, stem + Path.GetExtension(f));
        Film v = await Look(f); double have = size * 8 / v.Seconds, fps = Math.Min(v.Fps, 30);
        // No size named: half of what it was, but never blurrier than a good 720p picture needs.
        double want = limit > 0 ? limit * 8 / v.Seconds : Math.Min(have * 0.5, Math.Max(20e6 * 8 / v.Seconds, 2.2e6));
        foreach (double slack in new[] { 0.92, 0.8, 0.66 })
        {
            uint soundBits = want * slack > 700000 ? 128000u : 96000u;
            double picture = want * slack - (v.Sound ? soundBits : 0);
            if (picture < 100000) throw new Sorry("This video is too long to fit into " + s.Mb.ToString("0.##") + " MB and still look like anything. About " + Long(limit * 8 / 260000) + " is the most.");
            double k = Math.Min(1, Math.Sqrt(picture / (0.07 * v.W * v.H * fps)));   // fewer pixels when there is less room, so it stays sharp
            await Transcode(f, stem + ".mp4", Mp4Profile(v, v.W * k, v.H * k, picture, fps, v.Sound, soundBits));
            if (limit == 0 || Size(stem + ".mp4") <= limit) break;
        }
        if (limit > 0 && Size(stem + ".mp4") > limit) throw new Sorry("I tried three times and could not get this under " + s.Mb.ToString("0.##") + " MB.");
        return limit == 0 && Size(stem + ".mp4") >= size ? Copy(f, stem + "-same" + Path.GetExtension(f)) : stem + ".mp4";
    }

    static async Task<string> ShrinkSound(string f, Spell s, string to)
    {
        double limit = s.Mb * 1e6; if (limit > 0 && Size(f) <= limit) return Copy(f, Path.ChangeExtension(to, Path.GetExtension(f)));
        double seconds = (await (await Open(f)).Properties.GetMusicPropertiesAsync()).Duration.TotalSeconds;
        uint rate = 96; if (limit > 0 && seconds > 0) rate = new uint[] { 192, 160, 128, 96, 64, 48, 32 }.FirstOrDefault(r => r * 1000 / 8.0 * seconds < limit * 0.97);
        if (rate == 0) throw new Sorry("This recording is too long to fit into " + s.Mb.ToString("0.##") + " MB.");
        var p = MediaEncodingProfile.CreateMp3(AudioEncodingQuality.High); p.Audio.Bitrate = rate * 1000;
        if (rate < 64) { p.Audio.ChannelCount = 1; }
        await Transcode(f, to, p);
        return Size(to) >= Size(f) ? Copy(f, Path.Combine(Path.GetDirectoryName(to), "same" + Path.GetExtension(f))) : to;
    }

    static async Task<string> Mute(string f, string to)
    {
        if (Mp4.Rebuild(f, to, false, false)) return to;
        Film v = await Look(f); await Transcode(f, to, Mp4Profile(v, v.W, v.H, Rate(f, v), Math.Min(v.Fps, 60), false)); return to;
    }

    static double Rate(string f, Film v) { return Math.Max(1e6, Math.Min(Size(f) * 8 / v.Seconds * 1.2, 0.2 * v.W * v.H * Math.Min(v.Fps, 60))); }

    static async Task<string> TallVideo(string f, string to)
    {
        Film v = await Look(f); double w = v.Wide, h = v.High;
        if (w * 16 <= h * 9 * 1.02) return Copy(f, Path.ChangeExtension(to, Path.GetExtension(f)));   // already tall
        double cw = Math.Min(w, h * 9 / 16), ch = Math.Min(h, cw * 16 / 9);
        var crop = new VideoTransformEffectDefinition { CropRectangle = new Windows.Foundation.Rect((w - cw) / 2, (h - ch) / 2, cw, ch), OutputSize = new Windows.Foundation.Size(Even(cw), Even(ch)) };
        await Transcode(f, to, Mp4Profile(v, cw, ch, Rate(f, v) * 0.6, Math.Min(v.Fps, 60), v.Sound), t => t.AddVideoEffect(crop.ActivatableClassId, true, crop.Properties));
        return to;
    }

    static async Task<string> SpeedSound(string f, double by, string stem)
    {
        await Transcode(f, stem + "a.wav", MediaEncodingProfile.CreateWav(AudioEncodingQuality.High));
        Stretch.Wav(stem + "a.wav", stem + "b.wav", by); File.Delete(stem + "a.wav");
        await Transcode(stem + "b.wav", stem + ".mp3", MediaEncodingProfile.CreateMp3(AudioEncodingQuality.High)); File.Delete(stem + "b.wav");
        return stem + ".mp3";
    }

    static async Task<string> SpeedVideo(string f, double by, string stem)
    {
        Film v = await Look(f);
        string quick = await Mute(f, stem + "q.mp4"); Mp4.Hurry(quick, by);
        var film = new MediaComposition(); MediaClip clip = await MediaClip.CreateFromFileAsync(await Open(quick)); film.Clips.Add(clip);
        if (v.Sound)
        {
            await Transcode(f, stem + "a.wav", MediaEncodingProfile.CreateWav(AudioEncodingQuality.High));
            Stretch.Wav(stem + "a.wav", stem + "b.wav", by); File.Delete(stem + "a.wav");
            film.BackgroundAudioTracks.Add(await BackgroundAudioTrack.CreateFromFileAsync(await Open(stem + "b.wav")));
        }
        double fps = Math.Min(v.Fps * by, Math.Max(30, Math.Min(v.Fps, 60)));
        var result = await film.RenderToFileAsync(await New(stem + ".mp4"), MediaTrimmingPreference.Precise, Mp4Profile(v, v.Wide, v.High, Rate(f, v), fps, v.Sound));
        if (result != TranscodeFailureReason.None) throw new Sorry(CannotOpen);
        return stem + ".mp4";
    }

    const int GifFps = 12, GifLongest = 60;
    static async Task<string> Gif(string f, string to)
    {
        Film v = await Look(f);
        if (v.Seconds > GifLongest) throw new Sorry("This video is " + Math.Round(v.Seconds) + " seconds long. A GIF that long would be enormous, so I stop at " + GifLongest + ". Trim it first.");
        // Windows is slow at picking single frames out of a big video and fast at making a small one, so a small one comes first.
        double k = Math.Min(1, 480 / Math.Max(v.Wide, v.High)); string little = to + ".mp4";
        await Transcode(f, little, Mp4Profile(v, v.W * k, v.H * k, 4e6, GifFps, false));
        var film = new MediaComposition(); film.Clips.Add(await MediaClip.CreateFromFileAsync(await Open(little)));
        int frames = Math.Max(1, (int)(v.Seconds * GifFps)), done = 0;
        using (var o = await (await New(to)).OpenAsync(FileAccessMode.ReadWrite))
        {
            var gif = await BitmapEncoder.CreateAsync(BitmapEncoder.GifEncoderId, o);
            await gif.BitmapContainerProperties.SetPropertiesAsync(new BitmapPropertySet {
                { "/appext/Application", new BitmapTypedValue(Encoding.ASCII.GetBytes("NETSCAPE2.0"), Windows.Foundation.PropertyType.UInt8Array) },
                { "/appext/Data", new BitmapTypedValue(new byte[] { 3, 1, 0, 0, 0 }, Windows.Foundation.PropertyType.UInt8Array) } });   // loop for ever
            while (done < frames)
            {
                var times = Enumerable.Range(done, Math.Min(24, frames - done)).Select(i => TimeSpan.FromSeconds((i + 0.5) / GifFps)).ToList();
                foreach (ImageStream shot in await film.GetThumbnailsAsync(times, (int)Even(v.Wide * k), (int)Even(v.High * k), VideoFramePrecision.NearestFrame))
                    using (shot)
                    {
                        if (done > 0) await gif.GoToNextFrameAsync();
                        Pixels p = await Load(shot, 0);
                        gif.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, (uint)p.W, (uint)p.H, 96, 96, p.Bgra);
                        int due = (int)Math.Round((done + 1) * 100.0 / GifFps) - (int)Math.Round(done * 100.0 / GifFps);
                        await gif.BitmapProperties.SetPropertiesAsync(new BitmapPropertySet { { "/grctlext/Delay", new BitmapTypedValue((ushort)due, Windows.Foundation.PropertyType.UInt16) } });
                        done++;
                    }
            }
            await gif.FlushAsync();
        }
        File.Delete(little);
        return to;
    }

    // ---- photos ----

    sealed class Pixels
    {
        public byte[] Bgra; public int W, H; public bool Clear;   // Clear: some of it is see-through
        public Pixels Gray() { for (int i = 0; i < Bgra.Length; i += 4) Bgra[i] = Bgra[i + 1] = Bgra[i + 2] = (byte)((Bgra[i] * 29 + Bgra[i + 1] * 150 + Bgra[i + 2] * 77) >> 8); return this; }
        public Pixels Tall()
        {
            int w = Math.Min(W, H * 9 / 16), h = Math.Min(H, w * 16 / 9), x = (W - w) / 2, y = (H - h) / 2; var cut = new byte[w * h * 4];
            for (int r = 0; r < h; r++) System.Buffer.BlockCopy(Bgra, ((y + r) * W + x) * 4, cut, r * w * 4, w * 4);
            return new Pixels { Bgra = cut, W = w, H = h, Clear = Clear };
        }
        public Pixels OnWhite()
        {
            if (Clear) for (int i = 0; i < Bgra.Length; i += 4) { int a = Bgra[i + 3]; for (int c = 0; c < 3; c++) Bgra[i + c] = (byte)((Bgra[i + c] * a + 255 * (255 - a)) / 255); Bgra[i + 3] = 255; }
            Clear = false; return this;
        }
    }

    static async Task<Pixels> Load(string f, int longest)
    {
        try { using (var s = await (await Open(f)).OpenAsync(FileAccessMode.Read)) return await Load(s, longest); }
        catch (Sorry) { throw; }
        catch (OutOfMemoryException) { throw new Sorry("This photo is too large to open in memory."); }
        catch (Exception)
        {
            bool phone = Path.GetExtension(f).ToLowerInvariant().StartsWith(".hei");
            throw new Sorry(phone ? "Windows needs two add-ons to open iPhone photos. Search the Microsoft Store for \"HEIF Image Extensions\" and \"HEVC Video Extensions\", then drop this in again." : "Windows cannot open this photo. It may be damaged.");
        }
    }

    // Comes back the right way up, whatever way the camera was held.
    static async Task<Pixels> Load(IRandomAccessStream s, int longest)
    {
        BitmapDecoder d = await BitmapDecoder.CreateAsync(s);
        double k = longest > 0 ? Math.Min(1, longest / (double)Math.Max(d.PixelWidth, d.PixelHeight)) : 1;
        int w = Math.Max(1, (int)Math.Round(d.PixelWidth * k)), h = Math.Max(1, (int)Math.Round(d.PixelHeight * k));
        var t = new BitmapTransform { ScaledWidth = (uint)w, ScaledHeight = (uint)h, InterpolationMode = BitmapInterpolationMode.Fant };
        var data = await d.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, t, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);
        bool turned = d.OrientedPixelWidth != d.PixelWidth;
        var p = new Pixels { Bgra = data.DetachPixelData(), W = turned ? h : w, H = turned ? w : h };
        for (int i = 3; i < p.Bgra.Length; i += 4) if (p.Bgra[i] != 255) { p.Clear = true; break; }
        return p;
    }

    static async Task Encode(Pixels p, IRandomAccessStream o, bool png, double quality)
    {
        BitmapEncoder e = png ? await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, o)
            : await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, o, new BitmapPropertySet { { "ImageQuality", new BitmapTypedValue((float)quality, Windows.Foundation.PropertyType.Single) } });
        if (!png) p.OnWhite();
        e.SetPixelData(BitmapPixelFormat.Bgra8, p.Clear ? BitmapAlphaMode.Straight : BitmapAlphaMode.Ignore, (uint)p.W, (uint)p.H, 96, 96, p.Bgra);
        await e.FlushAsync();
    }

    static async Task<byte[]> Jpeg(Pixels p, double quality)
    {
        using (var m = new InMemoryRandomAccessStream())
        {
            await Encode(p, m, false, quality);
            var b = new byte[m.Size]; using (var r = new DataReader(m.GetInputStreamAt(0))) { await r.LoadAsync((uint)b.Length); r.ReadBytes(b); } return b;
        }
    }

    static async Task<string> SavePhoto(Pixels p, string ext, string stem, double quality)
    {
        bool png = ext == ".png"; string to = stem + (png ? ".png" : ".jpg");
        using (var o = await (await New(to)).OpenAsync(FileAccessMode.ReadWrite)) await Encode(p, o, png, quality);
        return to;
    }

    static async Task<string> ShrinkPhoto(string f, Spell s, string stem)
    {
        long size = Size(f); double limit = s.Mb * 1e6; if (s.Exact && size <= limit) return Copy(f, stem + Path.GetExtension(f));
        string made = null;
        foreach (int longest in new[] { 2048, 1600, 1280, 960, 640, 400 })
        {
            Pixels p = await Load(f, longest); made = await SavePhoto(p, p.Clear ? ".png" : ".jpg", stem, 0.8);
            if (s.Exact ? Size(made) <= limit : Size(made) < size * 0.9 || longest < 1600) break;
        }
        if (s.Exact && Size(made) > limit) throw new Sorry("I could not get this photo under " + s.Mb.ToString("0.##") + " MB.");
        return Size(made) >= size ? Copy(f, stem + "-same" + Path.GetExtension(f)) : made;
    }

    static async Task<string> CutOut(string f, Spell s, string stem)
    {
        Pixels p = await Load(f, 0); await Cutout.Apply(p.Bgra, p.W, p.H); p.Clear = true; return await SavePhoto(p, s.White ? ".jpg" : ".png", stem, 0.92);
    }

    static async Task<string> Private(string f, string ext, string stem)
    {
        if (KindOf(f) == Kind.Video) return await PrivateVideo(f, stem);
        if (ext == ".jpg" || ext == ".jpeg") { File.WriteAllBytes(stem + ext, Privacy.Jpeg(File.ReadAllBytes(f))); return stem + ext; }
        if (ext == ".png") { File.WriteAllBytes(stem + ext, Privacy.Png(File.ReadAllBytes(f))); return stem + ext; }
        return await SavePhoto(await Load(f, 0), ".jpg", stem, 0.95);   // drawn again from its pixels, so nothing hidden can come along
    }

    // Picture and sound are copied over; everything else stays behind. Other kinds of video are first turned into an MP4, then get the same treatment.
    static async Task<string> PrivateVideo(string f, string stem)
    {
        string to = stem + ".mp4"; if (Mp4.Rebuild(f, to, true, true)) return to;
        Film v = await Look(f); await Transcode(f, stem + "a.mp4", Mp4Profile(v, v.W, v.H, Rate(f, v), Math.Min(v.Fps, 60), v.Sound));
        if (!Mp4.Rebuild(stem + "a.mp4", to, true, true)) throw new Sorry("I could not be sure the location was gone from this video, so I am not giving you a copy.");
        File.Delete(stem + "a.mp4"); return to;
    }

    // ---- text and PDF ----

    static async Task<string> ReadText(string f, string to)
    {
        OcrEngine eye = OcrEngine.TryCreateFromUserProfileLanguages();
        if (eye == null) throw new Sorry("Windows has no text reader for your language. You can add one under Settings, Time and language, Language.");
        int most = (int)Math.Min(4000, OcrEngine.MaxImageDimension); var pages = new List<string>();
        if (KindOf(f) == Kind.Photo) pages.Add(await Read(eye, await Load(f, most)));
        else await EachPage(f, 200, async (p, w, h) => pages.Add(await Read(eye, p)));
        string all = string.Join("\r\n\r\n", pages.Where(t => t != ""));
        if (all == "") throw new Sorry("I could not find any words in this. Printed text works best; handwriting often does not.");
        File.WriteAllText(to, all, new UTF8Encoding(true)); return to;
    }

    static async Task<string> Read(OcrEngine eye, Pixels p)
    {
        p.OnWhite();
        var w = new DataWriter(); w.WriteBytes(p.Bgra);
        using (var b = SoftwareBitmap.CreateCopyFromBuffer(w.DetachBuffer(), BitmapPixelFormat.Bgra8, p.W, p.H, BitmapAlphaMode.Premultiplied))
            return string.Join("\r\n", (await eye.RecognizeAsync(b)).Lines.Select(l => l.Text));
    }

    static async Task EachPage(string f, double dpi, Func<Pixels, double, double, Task> use)
    {
        PdfDocument pdf;
        try { pdf = await PdfDocument.LoadFromFileAsync(await Open(f)); }
        catch (Exception) { throw new Sorry("I could not open the PDF \"" + Path.GetFileName(f) + "\". It may be damaged or locked with a password."); }
        for (uint i = 0; i < pdf.PageCount; i++)
            using (PdfPage page = pdf.GetPage(i)) using (var m = new InMemoryRandomAccessStream())
            {
                await page.RenderToStreamAsync(m, new PdfPageRenderOptions { DestinationWidth = (uint)Math.Max(1, Math.Min(page.Size.Width / 96 * dpi, 8000)) });
                await use(await Load(m, 0), page.Size.Width * 0.75, page.Size.Height * 0.75);
            }
    }

    /// <summary>One PDF out of photos and PDFs, in the order given.</summary>
    // shortcut: pages of existing PDFs become pictures, so their text can no longer be selected. Upgrade by copying PDF objects across when people ask.
    public static async Task Join(List<string> files, string to)
    {
        using (var w = new PdfWriter(to))
            foreach (string f in files)
            {
                if (KindOf(f) == Kind.Pdf) { await EachPage(f, 200, async (p, pw, ph) => w.Page(await Jpeg(p, 0.85), p.W, p.H, pw, ph)); continue; }
                Pixels photo = await Load(f, 3000); double longSide = 842, shortSide = 595;   // A4
                double k = Math.Min((photo.W > photo.H ? longSide : shortSide) / photo.W, (photo.W > photo.H ? shortSide : longSide) / photo.H);
                w.Page(await Jpeg(photo, 0.88), photo.W, photo.H, photo.W * k, photo.H * k);
            }
    }

    static async Task<string> ShrinkPdf(string f, Spell s, string to)
    {
        long size = Size(f); double limit = s.Exact ? s.Mb * 1e6 : size * 0.9; if (s.Exact && size <= limit) return Copy(f, to);
        foreach (int dpi in new[] { 130, 100, 75 })
        {
            File.Delete(to);
            using (var w = new PdfWriter(to)) await EachPage(f, dpi, async (p, pw, ph) => w.Page(await Jpeg(p, 0.65), p.W, p.H, pw, ph));
            if (Size(to) <= limit) return to;
        }
        if (s.Exact) throw new Sorry("I could not get this PDF under " + s.Mb.ToString("0.##") + " MB.");
        File.Delete(to); return Copy(f, to);
    }
}
