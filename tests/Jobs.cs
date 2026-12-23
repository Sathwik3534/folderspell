using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

/// <summary>Runs every spell on files it makes itself, then the magic folder as a whole. Takes about half a minute.</summary>
static class Jobs
{
    static int bad, good; static string dir;

    static int Main(string[] args)
    {
        // jobs.exe "<folder name>" <file> <empty folder>   tries one name on one file by hand
        if (args.Length == 3) try { Console.WriteLine(Path.GetFileName(Work.Run(Path.GetFullPath(args[1]), Spells.Read(args[0]), Path.GetFullPath(args[2])).GetAwaiter().GetResult())); return 0; } catch (Sorry e) { Console.WriteLine("SORRY " + e.Message); return 2; }
        dir = Path.Combine(Path.GetFullPath("bin"), "test"); if (Directory.Exists(dir)) { foreach (string x in Directory.GetFileSystemEntries(dir, "*", SearchOption.AllDirectories)) File.SetAttributes(x, System.IO.FileAttributes.Normal); Directory.Delete(dir, true); }
        Directory.CreateDirectory(dir);
        Make().GetAwaiter().GetResult(); Spell_tests(); Folder_tests();
        Console.WriteLine(bad == 0 ? "jobs: all " + good + " right" : "jobs: " + bad + " of " + (bad + good) + " WRONG");
        return bad == 0 ? 0 : 1;
    }

    static void Check(bool ok, string what) { if (ok) good++; else { bad++; Console.WriteLine("  WRONG: " + what); } }
    static string F(string n) { return Path.Combine(dir, n); }
    static byte[] B(string f) { return File.ReadAllBytes(f); }
    static bool Holds(string f, string s) { return Encoding.GetEncoding(28591).GetString(B(f)).Contains(s); }
    static string Do(string name, string file) { string w = F("w" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(w); return Work.Run(F(file), Spells.Read(name), w).GetAwaiter().GetResult(); }
    static string Fails(string name, string file) { try { return "made " + Do(name, file); } catch (Sorry e) { return e.Message; } }

    sealed class Clip { public double Seconds; public uint W, H; public bool Sound; public string Turn; }
    static Clip Look(string f) { return LookAsync(f).GetAwaiter().GetResult(); }
    static async Task<Clip> LookAsync(string f)
    {
        StorageFile file = await StorageFile.GetFileFromPathAsync(f); var p = await MediaEncodingProfile.CreateFromFileAsync(file); var v = await file.Properties.GetVideoPropertiesAsync();
        return new Clip { Seconds = v.Duration.TotalSeconds, W = v.Width, H = v.Height, Sound = p.Audio != null && p.Audio.SampleRate > 0, Turn = v.Orientation.ToString() };
    }

    static void Spell_tests()
    {
        string r = Do("under 0.5 mb", "film.mp4"); Check(new FileInfo(r).Length <= 500000 && Look(r).Sound && Math.Abs(Look(r).Seconds - 4) < 0.3, "shrink to a size");
        r = Do("make smaller", "film.mp4"); Check(new FileInfo(r).Length < new FileInfo(F("film.mp4")).Length, "shrink without a size");
        r = Do("under 100 mb", "film.mp4"); Check(B(r).SequenceEqual(B(F("film.mp4"))), "already small enough: an exact copy");
        Check(Fails("under 0.01 mb", "film.mp4").Contains("too long"), "impossible size explained");
        r = Do("small and tall", "film.mp4"); Check(r != null, "two things at once");
        r = Do("just the audio", "film.mp4"); Check(r.EndsWith(".mp3") && new FileInfo(r).Length > 10000, "audio");
        Check(Fails("just the audio", "quiet.mp4").Contains("no sound"), "audio from a silent film explained");
        r = Do("no sound", "film.mp4"); Check(!Look(r).Sound && Math.Abs(Look(r).Seconds - 4) < 0.3 && new FileInfo(r).Length < new FileInfo(F("film.mp4")).Length, "mute");
        r = Do("vertical", "film.mp4"); Check(Look(r).H > Look(r).W, "vertical");
        r = Do("vertical", "upright.mp4"); Check(B(r).SequenceEqual(B(F("upright.mp4"))), "vertical leaves an upright phone film alone");
        r = Do("small and under 0.4 mb", "upright.mp4"); Clip c = Look(r); Check(c.H > c.W || c.Turn != "Normal", "an upright phone film stays upright");
        r = Do("2x", "film.mp4"); Check(Math.Abs(Look(r).Seconds - 2) < 0.3 && Look(r).Sound, "2x");
        r = Do("gif", "film.mp4"); using (var g = Image.FromFile(r)) Check(g.GetFrameCount(FrameDimension.Time) == 48 && Holds(r, "NETSCAPE2.0"), "gif: 48 frames, loops");
        r = Do("no location", "film.mp4"); Check(Holds(F("film.mp4"), "+51.5007") && !Holds(r, "+51.5007") && Look(r).Sound && Math.Abs(Look(r).Seconds - 4) < 0.3, "location gone from a film");
        Check(Fails("no sound", "junk.mp4").StartsWith("Windows cannot open"), "a broken film explained"); Check(Fails("gif", "board.jpg").Contains("this is a photo"), "wrong kind of file explained");

        r = Do("no location", "phone.jpg"); Check(!Holds(r, "GPSLatitude") && !Holds(r, "hidden"), "location gone from a photo");
        using (var a = new Bitmap(F("phone.jpg"))) using (var b = new Bitmap(r)) { bool same = a.Size == b.Size; for (int i = 0; i < 400 && same; i++) same = a.GetPixel(i * 2, i * 3) == b.GetPixel(i * 2, i * 3); Check(same && b.PropertyItems.Any(p => p.Id == 0x112 && p.Value[0] == 6), "and the picture is untouched and still the right way up"); }
        r = Do("no location", "board.png"); Check(!Holds(r, "GPSLatitude"), "location gone from a PNG"); Check(Fails("no location", "cut.jpg").Contains("damaged"), "a damaged photo is refused, not passed off as clean");
        r = Do("jpg", "clear.png"); using (var b = new Bitmap(r)) Check(b.GetPixel(2, 2).R > 245 && b.GetPixel(2, 2).G > 245, "see-through becomes white, not black");
        r = Do("jpg", "phone.jpg"); Check(B(r).SequenceEqual(B(F("phone.jpg"))), "a JPG is already a JPG"); r = Do("png", "board.jpg"); Check(B(r)[1] == 'P', "png");
        r = Do("black and white", "board.jpg"); using (var b = new Bitmap(r)) { Color x = b.GetPixel(100, 30); Check(Math.Abs(x.R - x.G) < 6 && Math.Abs(x.G - x.B) < 6, "black and white"); }
        r = Do("make smaller", "phone.jpg"); using (var b = new Bitmap(r)) Check(b.Width > b.Height, "a shrunk photo is the right way up");
        r = Do("no background", "ball.jpg"); using (var b = new Bitmap(r)) Check(r.EndsWith(".png") && b.Size == new Size(900, 600) && b.GetPixel(450, 300).A == 255 && b.GetPixel(450, 300).R > 180 && b.GetPixel(20, 20).A == 0 && b.GetPixel(880, 580).A == 0, "the ball stays and the background goes");
        r = Do("white background", "ball.jpg"); using (var b = new Bitmap(r)) Check(r.EndsWith(".jpg") && b.GetPixel(20, 20).R > 250 && b.GetPixel(20, 20).B > 250 && b.GetPixel(450, 300).B < 120, "or turns white");
        Check(Fails("no background", "blank.jpg").Contains("main thing"), "no subject, no guess");
        r = Do("copy the text", "board.jpg"); Check(File.ReadAllText(r).Contains("Friday"), "text from a photo"); r = Do("copy the text", "phone.jpg"); Check(File.ReadAllText(r).Contains("Friday"), "text from a photo taken sideways");
        string pdf = F("all.pdf"); Work.Join(new List<string> { F("board.jpg"), F("phone.jpg") }, pdf).GetAwaiter().GetResult(); Check(Holds(pdf, "/Count 2"), "two photos, two pages");
        string two = F("again.pdf"); Work.Join(new List<string> { pdf, F("board.png") }, two).GetAwaiter().GetResult(); Check(Holds(two, "/Count 3"), "a PDF and a photo join up"); r = Do("copy the text", "again.pdf"); Check(File.ReadAllText(r).Split(new[] { "Friday" }, StringSplitOptions.None).Length == 4, "all three pages can be read");
        r = Do("make smaller", "again.pdf"); Check(new FileInfo(r).Length <= new FileInfo(two).Length, "shrink a PDF");
    }

    static void Folder_tests()
    {
        string root = F("magic"); Func<string, string> d = n => Path.Combine(root, n);
        Func<string, string[]> done = n => Directory.Exists(d(n + "\\done")) ? Directory.GetFiles(d(n + "\\done")).Select(Path.GetFileName).Where(x => x != ".folderspell").OrderBy(x => x).ToArray() : new string[0];
        Func<string, string> icon = n => { try { return File.ReadAllText(d(n + "\\desktop.ini")).Split(new[] { ".icons\\", ".ico" }, StringSplitOptions.None).Skip(1).FirstOrDefault(); } catch (IOException) { return null; } };
        Func<Func<bool>, bool> soon = ok => { for (int i = 0; i < 300; i++) { if (ok()) return true; Thread.Sleep(50); } return false; };
        Directory.CreateDirectory(d("no sound")); File.Copy(F("film.mp4"), d("no sound\\early.mp4"));
        using (new Keeper(root))
        {
            Check(soon(() => done("no sound").Length == 1), "a file that was waiting before the start is done");
            Directory.CreateDirectory(d("New folder")); Thread.Sleep(600); Check(icon("New folder") == null, "a folder still being named is left alone");
            Directory.Move(d("New folder"), d("holiday")); Check(soon(() => icon("holiday") == "unknown"), "an unknown name gets a question mark");
            File.Copy(F("board.jpg"), d("holiday\\board.jpg")); Thread.Sleep(1800); Check(done("holiday").Length == 0, "and nothing happens there");
            Directory.Move(d("holiday"), d("png")); Check(soon(() => done("png").SequenceEqual(new[] { "board.png" })), "renamed to something it knows, it gets to work");
            using (var slow = File.Create(d("no sound\\slow.mp4"))) { byte[] b = B(F("film.mp4")); slow.Write(b, 0, b.Length / 2); slow.Flush(); Thread.Sleep(2500); Check(done("no sound").Length == 1, "half a file is left alone"); slow.Write(b, b.Length / 2, b.Length - b.Length / 2); }
            Check(soon(() => done("no sound").Contains("slow - no sound.mp4")), "and done once it is complete");
            File.Copy(F("quiet.mp4"), d("no sound\\slow.mp4"), true); Check(soon(() => done("no sound").Contains("slow - no sound (2).mp4")) && done("no sound").Contains("slow - no sound.mp4"), "the same name again does not replace the first result");
            Check(B(d("no sound\\early.mp4")).SequenceEqual(B(F("film.mp4"))), "the original is exactly as it was");
            Directory.CreateDirectory(d("one pdf")); foreach (string n in new[] { "page 10.jpg", "page 2.jpg" }) File.Copy(F("board.jpg"), d("one pdf\\" + n)); Check(soon(() => done("one pdf").Length == 1), "pages are joined"); Thread.Sleep(1500); Check(done("one pdf").SequenceEqual(new[] { "All pages.pdf" }), "once");
            File.Copy(F("junk.mp4"), d("no sound\\junk.mp4")); Check(soon(() => done("no sound").Contains("junk - no sound - sorry.txt")), "a failure leaves a note");
        }
        Check(icon("png") == "asleep", "folders go to sleep when it stops");
        int had = done("no sound").Length; using (new Keeper(root)) { Thread.Sleep(3000); Check(done("no sound").Length == had && icon("png") == "png", "starting again repeats nothing"); }
    }

    // ---- test files, made from scratch ----

    static async Task Make()
    {
        using (var b = new Bitmap(1600, 1000)) using (var g = Graphics.FromImage(b)) using (var font = new Font("Segoe UI", 54))
        {
            g.Clear(Color.White); g.FillRectangle(Brushes.Red, 0, 0, 200, 60); g.DrawString("Team meeting Friday 3pm", font, Brushes.Black, 80, 120); g.DrawString("Order 24 chairs", font, Brushes.Black, 80, 300);
            b.Save(F("board.jpg"), ImageFormat.Jpeg); b.Save(F("plain.png"), ImageFormat.Png); b.RotateFlip(RotateFlipType.Rotate270FlipNone); b.Save(F("side.jpg"), ImageFormat.Jpeg);
        }
        using (var b = new Bitmap(300, 200)) { using (var g = Graphics.FromImage(b)) g.FillEllipse(Brushes.Orange, 50, 20, 150, 150); b.Save(F("clear.png"), ImageFormat.Png); }
        using (var b = new Bitmap(900, 600)) using (var g = Graphics.FromImage(b))
        {
            g.Clear(Color.FromArgb(120, 150, 165)); b.Save(F("blank.jpg"), ImageFormat.Jpeg);
            using (var shape = new System.Drawing.Drawing2D.GraphicsPath()) { shape.AddEllipse(300, 150, 300, 300); using (var shade = new System.Drawing.Drawing2D.PathGradientBrush(shape) { CenterColor = Color.FromArgb(255, 190, 60), SurroundColors = new[] { Color.FromArgb(200, 70, 10) } }) g.FillPath(shade, shape); }
            b.Save(F("ball.jpg"), ImageFormat.Jpeg);
        }
        byte[] exif = { 0xFF, 0xE1, 0, 0x22, 0x45, 0x78, 0x69, 0x66, 0, 0, 0x4D, 0x4D, 0, 0x2A, 0, 0, 0, 8, 0, 1, 1, 0x12, 0, 3, 0, 0, 0, 1, 0, 6, 0, 0, 0, 0, 0, 0 };
        byte[] xmp = Encoding.ASCII.GetBytes("http://ns.adobe.com/xap/1.0/\0<exif:GPSLatitude>51,30.042N</exif:GPSLatitude>"), side = B(F("side.jpg"));
        File.WriteAllBytes(F("phone.jpg"), side.Take(2).Concat(exif).Concat(new byte[] { 0xFF, 0xE1, 0, (byte)(xmp.Length + 2) }).Concat(xmp).Concat(side.Skip(2)).Concat(Encoding.ASCII.GetBytes("a hidden film, GPSLatitude")).ToArray());
        File.WriteAllBytes(F("cut.jpg"), B(F("phone.jpg")).Take(300).ToArray());
        byte[] png = B(F("plain.png")), note = Encoding.ASCII.GetBytes("tEXtComment\0GPSLatitude 51.5"); File.WriteAllBytes(F("board.png"), png.Take(33).Concat(new byte[] { 0, 0, 0, (byte)(note.Length - 4) }).Concat(note).Concat(new byte[4]).Concat(png.Skip(33)).ToArray());
        File.WriteAllBytes(F("junk.mp4"), Enumerable.Range(0, 90000).Select(i => (byte)(i * 7919 >> 3)).ToArray());

        using (var w = new BinaryWriter(File.Create(F("tone.wav")))) { int n = 44100 * 4; w.Write("RIFF".ToCharArray()); w.Write(36 + n * 2); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(44100); w.Write(88200); w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(n * 2); for (int i = 0; i < n; i++) w.Write((short)(9000 * Math.Sin(i * 0.0627))); }
        await Film("quiet.mp4", false); await Film("loud.mp4", true);
        byte[] film = B(F("loud.mp4")); int moov = Find(film, "moov"); if (moov + (int)Big(film, moov) != film.Length) throw new Exception("the test needs a film that ends with its index");
        byte[] place = { 0, 0, 0, 38, 0x75, 0x64, 0x74, 0x61, 0, 0, 0, 30, 0xA9, 0x78, 0x79, 0x7A, 0, 18, 0x15, 0xC7 }; film = film.Concat(place).Concat(Encoding.ASCII.GetBytes("+51.5007-000.1246/")).ToArray();
        long size = film.Length - moov; for (int i = 0; i < 4; i++) film[moov + i] = (byte)(size >> (24 - 8 * i)); File.WriteAllBytes(F("film.mp4"), film);
        // The same film, held upright: turn the picture track with the numbers a phone writes.
        for (int t = moov; (t = Next(film, "tkhd", t)) > 0; t += 8) { int m = t + 8 + (film[t + 8] == 1 ? 52 : 40); if (Big(film, m + 36) == 0) continue; int[] turn = { 0, 0x10000, 0, -0x10000, 0, 0, (int)Big(film, m + 40), 0, 0x40000000 }; for (int k = 0; k < 9; k++) for (int i = 0; i < 4; i++) film[m + k * 4 + i] = (byte)(turn[k] >> (24 - 8 * i)); }
        File.WriteAllBytes(F("upright.mp4"), film);
    }

    static async Task Film(string name, bool sound)
    {
        var c = new MediaComposition(); StorageFile photo = await StorageFile.GetFileFromPathAsync(F("board.jpg"));
        for (int i = 0; i < 4; i++) c.Clips.Add(i % 2 == 0 ? await MediaClip.CreateFromImageFileAsync(photo, TimeSpan.FromSeconds(1)) : MediaClip.CreateFromColor(new Windows.UI.Color { A = 255, R = 30, G = (byte)(60 * i), B = 200 }, TimeSpan.FromSeconds(1)));
        if (sound) c.BackgroundAudioTracks.Add(await BackgroundAudioTrack.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(F("tone.wav"))));
        var p = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p); p.Video.Bitrate = 6000000; if (!sound) p.Audio = null;
        StorageFile to = await (await StorageFolder.GetFolderFromPathAsync(dir)).CreateFileAsync(name, CreationCollisionOption.ReplaceExisting);
        if (await c.RenderToFileAsync(to, MediaTrimmingPreference.Precise, p) != TranscodeFailureReason.None) throw new Exception("could not make " + name);
    }

    static long Big(byte[] b, int i) { return ((long)b[i] << 24) | ((long)b[i + 1] << 16) | ((long)b[i + 2] << 8) | b[i + 3]; }
    static int Next(byte[] b, string type, int from) { for (int i = from + 4; i + 4 <= b.Length; i++) if (b[i] == type[0] && b[i + 1] == type[1] && b[i + 2] == type[2] && b[i + 3] == type[3]) return i - 4; return -1; }
    static int Find(byte[] b, string type) { for (int p = 0; p + 8 <= b.Length;) { if (Encoding.ASCII.GetString(b, p + 4, 4) == type) return p; long n = Big(b, p); if (n == 1) n = (Big(b, p + 8) << 32) | Big(b, p + 12); if (n < 8) break; p += (int)n; } return -1; }
}
