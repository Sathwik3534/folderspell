using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>One thing a folder has been asked to do.</summary>
public sealed class Spell
{
    public string Does;
    public double Mb;        // shrink: the size to stay under, 0 when none was named
    public bool Exact;       // shrink: the person typed that size themselves
    public double By = 2;    // speed
    public bool White;       // cutout: they asked for a white background, not a see-through one

    /// <summary>Added to the result's file name. Empty when the new file type already tells the story.</summary>
    public string Label
    {
        get
        {
            switch (Does)
            {
                case "shrink": return Exact ? "under " + Num(Mb) + " MB" : "small";
                case "mute": return "no sound";
                case "vertical": return "tall";
                case "speed": return Num(By) + "x";
                case "gray": return "black and white";
                case "private": return "no location";
                case "cutout": return White ? "white background" : "no background";
                default: return "";
            }
        }
    }

    public string Says
    {
        get
        {
            switch (Does)
            {
                case "shrink": return Mb > 0 ? "make files smaller than " + Num(Mb) + " MB" : "make files smaller";
                case "audio": return "keep only the sound, as an MP3";
                case "mute": return "take the sound out";
                case "gif": return "turn videos into a GIF that loops";
                case "vertical": return "crop to a tall 9:16 shape";
                case "speed": return "play it at " + Num(By) + "x speed";
                case "gray": return "make photos black and white";
                case "private": return "remove the location and other hidden details";
                case "cutout": return White ? "put the main thing on a white background" : "cut out the background";
                case "text": return "copy the words out of photos and PDFs";
                case "merge": return "join everything into one PDF";
                case "pdf": return "turn photos into PDFs";
                case "jpg": return "turn photos into JPGs";
                case "png": return "turn photos into PNGs";
                default: return Does;
            }
        }
    }

    static string Num(double n) { return n.ToString("0.##", CultureInfo.InvariantCulture); }
}

/// <summary>
/// Reads a folder name. Fixed rules, no guessing: an empty list means "?" and nothing happens.
/// tests/names.tsv holds hundreds of names and what each must give, so a change here shows exactly what else it moved.
/// </summary>
public static class Spells
{
    const string No = @"(?:no|without|remov\w*|delet\w*|eras\w*|strip\w*|hid(?:e|ing|den)|minus|take (?:out|off|away)|get rid of|dont (?:show|want)|lose|kill|cut)";
    const string Media = @"(?:videos?|vids?|clips?|photos?|pics?|pictures?|images?|files?|scans?)";
    const string Place = @"(?:discord|disc|whats ?app|e?mail|gmail|attachments?)";
    const string Fill = @"(?: (?:the|a|my|our|your|this|these|that|all|any|it|from|of|background|people|photo|home|house|gps))*";
    const string Page = @"(?:pdfs?|docs?|documents?|pages?|scans?|files?|papers?|sheets?)";
    const string Voice = @"(?:sounds?|audio|noise|music|voices?|talk\w*|speech|volume|chat\w*)";

    const string Gray = @"(?:make|turn|to|into|in|as|go) (?:\w+ )?black ?(?:and|n)? ?white|^black ?(?:and|n)? ?white$|^b ?(?:and|n) ?w$|gr[ae]yscale|monochrome";
    const string Gif = @"gif|gifify|loop|loops|looped|looping|(?:on|play|keep\w*) repeat\w*|repeat\w* (?:it|this|clip|video|forever|over)|" + Media + @" repeat\w*|repeats?$|over and over|again and again|(?:play|plays|playing) forever";
    const string Mute = No + Fill + " " + Voice + @"|mut(?:e|ed|ing)|silent|silence (?:it|this|them|" + Media + @")|shut (?:them|it|him|her|everyone) up|quiet " + Media + @"|(?:only|just|keep)(?: the)? (?:picture|video|visuals?)(?: only)?$|(?:picture|video|visuals?) only";
    const string NotMute = @"silent (?:movies?|films?|night|disco|auction|era)|(?:no|without) (?:video|picture)";
    const string Audio = @"(?:audio|sounds?|music|songs?) (?:only|track|version|extract\w*|file|please|for|from|out)|(?:only|just|extract|get|rip|keep|want|need)" + Fill + @" (?:audio|sounds?|music|songs?)|(?:to|into|as|make|turn) (?:\w+ )?(?:audio|mp3|music|song|sound)|(?:audio|mp3)$|mp3 (?:for|from|please|only|of)|^mp3s?$|" + No + @"(?: the)? (?:video|picture)|(?:listen|play) (?:to it |it )?in (?:the |my )?car|(?:just|only)(?: to)? listen|listen only";
    const string Cutout = No + Fill + @" (?:backgrounds?|back ground|bg|backdrop|table|kitchen|clutter|mess|wall|surroundings|everything else|stuff behind|(?:rest|table) behind)|nobg|cut ?outs?|cut (?:it|them|item|items|product|products) out|transparent|(?:white|plain|clean|blank) (?:background|bg)|(?:only|just)(?: the| show the| show)? (?:product|item|items|object|thing|things)|(?:product|item|items|object|thing) only|(?:background|backgrounds|bg|table) (?:removed|remover|gone|off|out|removal|away)";
    const string Private = No + Fill + @" (?:location|gps|metadata|meta|exif|address|place|geotags?|where|info|home)|exif|(?:location|gps|address|metadata) (?:off|free|removed|gone|hidden)|(?:private|privacy|anonymous) " + Media + @"|safe to (?:post|share)|where (?:i|we) live|make (?:it |them |these )?(?:private|anonymous)";
    const string Vertical = @"(?:make|turn|to|into|as|go) (?:\w+ ){0,2}(?:vertical|portrait|upright|tall)|^(?:vertical|upright|tall|tik ?tok|reels?)$|(?:vertical|upright|tall|portrait|up and down) (?:" + Media + @"|for|version|crop|mode|please|and|under|small\w*)|" + Media + @" (?:vertical|upright|tall|portrait)|9 ?(?:x|by)? ?16|for (?:\w+ )?(?:tik ?tok|reels?|shorts|insta\w*|stories)|tik ?tok (?:size|sized|ready|version|vertical|portrait|resize|crop|shape|format|fit|" + Media + @")|" + Media + @" tik ?tok|(?:fit|fits|fill|fills)(?: the| my| a| on)* phone(?: screen)?|phone (?:shape|size|screen)";
    const string Text = @"(?:text|words?|writing) (?:only|from|out|extract\w*|please)|(?:just|only|get|copy|extract|read|type|want|need|give me)" + Fill + @" (?:text|words?|writing|whats written)|type (?:it|this|up|out|that|them)|ocr|transcri(?:be|pt|ption)|(?:to|into|as) (?:\w+ )?(?:text|words|writing)|(?:white ?board|board|photo|picture|pic|image|notes) (?:text|words|writing)|^(?:text|words)$";
    const string Times = @"\b(\d(?:\.\d+)?) ?x\b|\bx ?(\d(?:\.\d)?)\b|\b(\d(?:\.\d)?) times (?:faster|speed)";
    const string Speed = @"doubled? (?:the )?(?:speed|time)|speed (?:it |this )?(?:double|x ?2|twice)|twice (?:as fast|the speed)|half (?:the |of )?(?:time|length)|sp(?:eed|ed)(?:ed)? ?(?:it |this |them |video |lecture |\w+ )?up|sped|faster|^fast$|fast (?:forward|version|lecture|video|play\w*|speed)|(?:play|make|go|lecture|video)(?: it)? (?:\w+ )?fast|quicker|(?:in|to|into) (?:1|one|an|half an|half) (?:hour|hr)";
    const string Merge = @"combin(?:e|ed|ing)|merg(?:e|ed|ing)|join (?:\w+ )?(?:\w+ )?(?:" + Page + @"|together|them|up)|stitch\w*|put (?:\w+ ){0,3}together|(?:" + Page + @"|all) together|(?:one|single|1) (?:pdf|doc|document|file)|(?:all|" + Page + @"|make|in|into|as|to) (?:\w+ )?(?:one|single)$";
    const string Pdf = @"^pdf$|(?:to|into|as|make|convert) (?:a )?pdf";
    const string Jpg = @"jpe?gs?|heic|(?:wont|not|doesnt|dont|cant|refuses?)(?: be)? (?:accept\w*|take|open|upload\w*|work\w*)|(?:accepts?|takes) (?:them|it|photos|pics)|wrong (?:file |photo |picture )?(?:type|format)|(?:change|fix|convert) (?:\w+ )?(?:file |photo |picture )?(?:type|format)";
    const string Png = @"^pngs?$|(?:to|into|as|make|convert) (?:a )?png";
    const string Small = @"small(?:er|est)?$|smaller|small (?:enough|size|sized|version|holiday|please|for|" + Media + @")|(?:make|made|" + Media + @") (?:\w+ ){0,3}small|shrink\w*|compress\w*|squash (?:it|this|" + Media + @")|squeez(?:e|ed) (?:it|this|" + Media + @")|reduc(?:e|ed|ing)|lighter|less (?:big|heavy)|too (?:big|large|heavy|long to send)|(?:make|" + Media + @") (?:\w+ )?(?:tiny|mini|light)|resiz(?:e|ed|ing)|size limit|(?:wont|cant|doesnt|too big to) (?:attach|send|fit)|low(?:er)? size";
    const string ForPlace = @"(?:for|to|on|via|fits?|fit in|4) (?:my |the )?" + Place + @"|" + Place + @" (?:size|sized|ready|friendly|ok|version|limit|fit)";

    static readonly string[][] Clashes = {
        new[] { "audio", "mute" }, new[] { "audio", "gif" }, new[] { "audio", "vertical" }, new[] { "jpg", "png" },
        new[] { "jpg", "merge" }, new[] { "text", "merge" }, new[] { "text", "cutout" }, new[] { "text", "audio" } };

    // The order the work is done in when a name asks for two things.
    static readonly string[] Order = { "private", "cutout", "vertical", "mute", "speed", "gray", "shrink", "audio", "gif", "jpg", "png", "text", "pdf", "merge" };

    public static List<Spell> Read(string name)
    {
        string s = Plain(name);
        var a = new Dictionary<string, Spell>();
        Action<string> add = does => a[does] = new Spell { Does = does };

        Match size = Regex.Match(s, @"(\d+(?:\.\d+)?) ?(kb|mb|gb|megs?|megabytes?)\b");
        if (Has(s, Gray)) add("gray");
        if (Has(s, Gif)) add("gif");
        if (Has(s, Mute) && !Has(s, NotMute)) add("mute");
        if (!a.ContainsKey("mute") && Has(s, Audio)) add("audio");
        if (Has(s, Cutout)) { add("cutout"); a["cutout"].White = Has(s, "white (?:background|bg)"); }
        if (Has(s, Private)) add("private");
        if (Has(s, Vertical)) add("vertical");
        if (Has(s, Text)) add("text");

        Match x = Regex.Match(s, Times);
        bool shape = Regex.IsMatch(s, "9 ?x ?16");
        if ((x.Success && !shape) || Has(s, Speed))
        {
            add("speed");
            if (x.Success) a["speed"].By = Number(x.Groups[1].Success ? x.Groups[1].Value : x.Groups[2].Success ? x.Groups[2].Value : x.Groups[3].Value);
        }

        if (Has(s, Merge)) add("merge"); else if (Has(s, Pdf)) add("pdf");
        if (Has(s, Jpg)) add("jpg");
        if (Has(s, Png)) add("png");

        if (size.Success || Has(s, Small) || (Has(s, ForPlace) && a.Count == 0))
        {
            add("shrink");
            a["shrink"].Exact = size.Success && Number(size.Groups[1].Value) > 0;
            a["shrink"].Mb = a["shrink"].Exact ? Number(size.Groups[1].Value) * Unit(size.Groups[2].Value) : Limit(s);
        }
        if (a.ContainsKey("shrink") && !size.Success && Has(s, @"resize\w*|wont|cant") && (a.ContainsKey("vertical") || a.ContainsKey("jpg"))) a.Remove("shrink");
        if (a.ContainsKey("gif")) { a.Remove("mute"); a.Remove("speed"); }
        if (a.ContainsKey("audio") && Has(s, "car")) a.Remove("speed");

        if (a.Count > 2 || Clashes.Any(c => a.ContainsKey(c[0]) && a.ContainsKey(c[1]))) return new List<Spell>();
        if (a.ContainsKey("speed") && (a["speed"].By < 0.25 || a["speed"].By > 8)) return new List<Spell>();
        return a.Values.OrderBy(v => Array.IndexOf(Order, v.Does)).ToList();
    }

    static string Plain(string name)
    {
        string s = Regex.Replace(name.ToLowerInvariant().Normalize(NormalizationForm.FormKD), "[\u0300-\u036f'\u2019]", "");
        s = Regex.Replace(s, "[^a-z0-9.]+", " ");
        s = Regex.Replace(s, @"\.(?![0-9])", " ");
        return Regex.Replace(s, @"\s+", " ").Trim();
    }

    static bool Has(string s, string pattern) { return Regex.IsMatch(s, @"\b(?:" + pattern + @")\b"); }
    static double Number(string n) { return double.Parse(n, CultureInfo.InvariantCulture); }
    static double Unit(string u) { return u[0] == 'k' ? 0.001 : u[0] == 'g' ? 1000 : 1; }

    // What each service lets a free account send, in MB. Email is lower than the advertised 25 because attachments grow by a third on the way.
    static double Limit(string s)
    {
        return Has(s, "discord|disc") ? 20 : Has(s, "whats ?app") ? 16 : Has(s, "e?mail|gmail|attachments?") ? 18 : 0;
    }
}
