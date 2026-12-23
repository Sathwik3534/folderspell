using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

/// <summary>Writes a PDF whose pages are JPEG pictures.</summary>
public sealed class PdfWriter : IDisposable
{
    readonly FileStream f; readonly List<long> at = new List<long> { 0, 0 }; readonly List<int> pages = new List<int>();   // objects 1 and 2 are written last

    public PdfWriter(string path) { f = new FileStream(path, FileMode.CreateNew); Put("%PDF-1.4\n%\u00e2\u00e3\u00cf\u00d3\n"); }
    public int Pages { get { return pages.Count; } }

    /// <param name="width">page width in points (1/72 inch)</param>
    public void Page(byte[] jpeg, int pixelsWide, int pixelsHigh, double width, double height)
    {
        int image = Begin(); Put("<</Type/XObject/Subtype/Image/Width " + pixelsWide + "/Height " + pixelsHigh + "/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/DCTDecode/Length " + jpeg.Length + ">>stream\n");
        f.Write(jpeg, 0, jpeg.Length); Put("\nendstream endobj\n");
        string draw = "q " + N(width) + " 0 0 " + N(height) + " 0 0 cm /I Do Q";
        int content = Begin(); Put("<</Length " + draw.Length + ">>stream\n" + draw + "\nendstream endobj\n");
        pages.Add(Begin()); Put("<</Type/Page/Parent 2 0 R/MediaBox[0 0 " + N(width) + " " + N(height) + "]/Resources<</XObject<</I " + image + " 0 R>>>>/Contents " + content + " 0 R>>endobj\n");
    }

    public void Dispose()
    {
        at[0] = f.Position; Put("1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n");
        at[1] = f.Position; Put("2 0 obj<</Type/Pages/Count " + pages.Count + "/Kids[" + string.Join(" ", pages.ConvertAll(p => p + " 0 R")) + "]>>endobj\n");
        long xref = f.Position; Put("xref\n0 " + (at.Count + 1) + "\n0000000000 65535 f \n");
        foreach (long a in at) Put(a.ToString("D10") + " 00000 n \n");
        Put("trailer<</Size " + (at.Count + 1) + "/Root 1 0 R>>\nstartxref\n" + xref + "\n%%EOF\n"); f.Dispose();
    }

    int Begin() { at.Add(f.Position); Put(at.Count + " 0 obj"); return at.Count; }
    void Put(string s) { byte[] b = Encoding.GetEncoding(28591).GetBytes(s); f.Write(b, 0, b.Length); }
    static string N(double d) { return d.ToString("0.##", CultureInfo.InvariantCulture); }
}
