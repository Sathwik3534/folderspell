using System;
using System.IO;
using System.Linq;

static class Names
{
    static int Main(string[] args)
    {
        int bad = 0, all = 0;
        foreach (string line in File.ReadAllLines(args[0]))
        {
            string[] p = line.Split('\t'); all++;
            string got = string.Join("+", Spells.Read(p[1]).Select(s => s.Does).OrderBy(d => d, StringComparer.Ordinal));
            if (got == "") got = "?";
            if (got != p[0]) { bad++; Console.WriteLine("  \"" + p[1] + "\" gave " + got + ", expected " + p[0]); }
        }
        Action<string, string> says = (name, want) => { all++; string got = string.Join(", ", Spells.Read(name).Select(s => s.Says)); if (got != want) { bad++; Console.WriteLine("  \"" + name + "\" says \"" + got + "\", expected \"" + want + "\""); } };
        says("under 10mb", "make files smaller than 10 MB");
        says("small enough for Discord", "make files smaller than 20 MB");
        says("make smaller", "make files smaller");
        says("white background", "put the main thing on a white background");
        says("no background", "cut out the background");
        says("1.5x", "play it at 1.5x speed");
        says("vertical under 8 MB", "crop to a tall 9:16 shape, make files smaller than 8 MB");
        // Everything the app itself suggests has to work.
        foreach (string pair in "small enough for Discord=shrink|just the audio=audio|make it a gif=gif|no sound=mute|remove location=private|copy the text=text|all into one pdf=merge|under 8 MB=shrink|vertical for TikTok=vertical|2x=speed|1.5x=speed|make smaller=shrink|small enough for email=shrink|jpg=jpg|png=png|black and white=gray|crop for tiktok size=vertical|to pdf=pdf|no background=cutout|white background=cutout|heic to jpg=jpg|no sound and under 8 MB=mute+shrink|vertical and small=vertical+shrink".Split('|'))
        { all++; string[] p = pair.Split('='); string got = string.Join("+", Spells.Read(p[0]).Select(s => s.Does)); if (got != p[1]) { bad++; Console.WriteLine("  suggested name \"" + p[0] + "\" gave " + got); } }
        Console.WriteLine(bad == 0 ? "names: all " + all + " right" : "names: " + bad + " of " + all + " WRONG");
        return bad == 0 ? 0 : 1;
    }
}
