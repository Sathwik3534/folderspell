using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

/// <summary>Draws the folder icons and puts them on folders. The icon is how a folder says what it understood.</summary>
public static class Faces
{
    public const string Unknown = "unknown", Working = "working", Asleep = "asleep";
    const string Icons = "Segoe MDL2 Assets", Letters = "Segoe UI";

    public static string For(Spell s) { return s.Does == "speed" ? "speed " + s.By.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : s.Does; }

    /// <summary>Makes the icon file if it is not there yet, and gives back its path.</summary>
    public static string IconFile(string dir, string face)
    {
        string path = Path.Combine(dir, face + ".ico"); if (File.Exists(path)) return path;
        var sizes = new[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 }; var pictures = new List<byte[]>();
        foreach (int n in sizes) using (Bitmap b = Draw(face, n)) using (var m = new MemoryStream()) { b.Save(m, ImageFormat.Png); pictures.Add(m.ToArray()); }
        using (var w = new BinaryWriter(File.Create(path)))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length); int at = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) { byte n = (byte)(sizes[i] % 256); w.Write(n); w.Write(n); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(pictures[i].Length); w.Write(at); at += pictures[i].Length; }
            foreach (byte[] p in pictures) w.Write(p);
        }
        return path;
    }

    public static Bitmap Draw(string face, int size)
    {
        Color front, back; string sign; string font = Letters;
        switch (face)
        {
            case Unknown: front = Color.FromArgb(0x8A, 0x90, 0x9A); back = Color.FromArgb(0x67, 0x6D, 0x77); sign = "?"; break;
            case Asleep: front = Color.FromArgb(0xC3, 0xC8, 0xD0); back = Color.FromArgb(0xA3, 0xA9, 0xB3); sign = "z"; break;
            case Working: front = Color.FromArgb(0xE8, 0x8A, 0x0C); back = Color.FromArgb(0xB3, 0x66, 0x00); sign = "\u2022\u2022\u2022"; break;
            default: front = Color.FromArgb(0x1C, 0x9A, 0x58); back = Color.FromArgb(0x11, 0x6B, 0x3B); sign = Sign(face, out font); break;
        }
        var b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(b)) using (var dark = new SolidBrush(back)) using (var light = new SolidBrush(front))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float u = size / 32f;
            Round(g, dark, 2 * u, 4 * u, 13 * u, 10 * u, 2.2f * u); Round(g, dark, 2 * u, 6.5f * u, 28 * u, 19 * u, 2.2f * u);
            Round(g, light, 2 * u, 9.5f * u, 28 * u, 18.5f * u, 2.2f * u);
            var box = new RectangleF(3 * u, 10.5f * u, 26 * u, 17 * u);
            using (var path = new GraphicsPath()) using (var family = new FontFamily(font))
            {
                path.AddString(sign, family, (int)(font == Icons ? FontStyle.Regular : FontStyle.Bold), 100, PointF.Empty, StringFormat.GenericTypographic);
                RectangleF r = path.GetBounds(); float k = Math.Min(box.Width * 0.84f / r.Width, box.Height * (sign.Length > 1 ? 0.62f : 0.74f) / r.Height);
                using (var m = new Matrix()) { m.Translate(box.X + box.Width / 2, box.Y + box.Height / 2); m.Scale(k, k); m.Translate(-r.X - r.Width / 2, -r.Y - r.Height / 2); path.Transform(m); }
                g.FillPath(Brushes.White, path);
            }
        }
        return b;
    }

    static string Sign(string face, out string font)
    {
        font = Letters;
        if (face.StartsWith("speed ")) return face.Substring(6) + "\u00d7";
        switch (face)
        {
            case "gif": return "GIF"; case "jpg": return "JPG"; case "png": return "PNG"; case "pdf": case "merge": return "PDF"; case "text": return "Aa";
        }
        font = Icons;
        switch (face)
        {
            case "shrink": return "\uE73F"; case "audio": return "\uE8D6"; case "mute": return "\uE74F"; case "vertical": return "\uE8EA"; case "private": return "\uE72E"; case "gray": return "\uE793"; case "cutout": return "\uE8C6";
            default: font = Letters; return "\u2713";
        }
    }

    static void Round(Graphics g, Brush b, float x, float y, float w, float h, float r)
    {
        using (var p = new GraphicsPath()) { float d = r * 2; p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90); p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90); p.CloseFigure(); g.FillPath(b, p); }
    }

    /// <summary>Uses Windows' own folder customisation, the same as Properties, Customize, Change icon.</summary>
    public static void Wear(string folder, string icon, string tip)
    {
        var s = new FolderSettings { Mask = 0x4 | 0x10, Tip = tip, Icon = icon }; s.Size = (uint)Marshal.SizeOf(typeof(FolderSettings));
        SHGetSetFolderCustomSettings(ref s, folder, 2);
        SHChangeNotify(0x2000, 0x1005, folder, null);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FolderSettings
    {
        public uint Size, Mask; public IntPtr View; public string Template; public uint TemplateLength; public string TemplateVersion;
        public string Tip; public uint TipLength; public IntPtr Class; public uint Flags; public string Icon; public uint IconLength; public int IconIndex; public string Logo; public uint LogoLength;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetSetFolderCustomSettings(ref FolderSettings s, string path, uint how);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern void SHChangeNotify(int what, uint flags, string path, string none);
}
