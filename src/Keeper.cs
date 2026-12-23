using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

/// <summary>
/// Looks after the one magic folder. Every time something changes it looks at the whole folder again and works out what is still to do,
/// so it does not matter what order things happen in or whether the program was running at the time.
/// </summary>
public sealed class Keeper : IDisposable
{
    const string Done = "done", Memory = ".folderspell",
        Temp = "~folderspell is working";   // not hidden: Windows' media tools refuse hidden folders, and it shows something is happening
    static readonly string[] NotYet = { ".crdownload", ".part", ".partial", ".download", ".tmp" };   // still being downloaded

    readonly string root, icons; readonly object gate = new object();
    readonly FileSystemWatcher watch; readonly Timer timer; readonly Thread hand;
    readonly BlockingCollection<Action> jobs = new BlockingCollection<Action>();
    readonly Dictionary<string, string> worn = new Dictionary<string, string>();        // folder -> face and tip it has now
    readonly Dictionary<string, string> before = new Dictionary<string, string>();      // file -> size and date last time we looked
    readonly Dictionary<string, DateTime> changed = new Dictionary<string, DateTime>(); // folder -> when its contents last changed, for joining
    readonly HashSet<string> named = new HashSet<string>(StringComparer.OrdinalIgnoreCase), queued = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    string busy; bool closing;

    public Keeper(string root)
    {
        this.root = root; Directory.CreateDirectory(root);
        icons = Path.Combine(root, ".icons"); Directory.CreateDirectory(icons).Attributes |= FileAttributes.Hidden;
        foreach (string t in Folders().Select(d => Path.Combine(d, Done, Temp)).Where(Directory.Exists)) try { Directory.Delete(t, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        timer = new Timer(_ => Look(), null, Timeout.Infinite, Timeout.Infinite);
        watch = new FileSystemWatcher(root) { IncludeSubdirectories = true, InternalBufferSize = 65536, NotifyFilter = NotifyFilters.DirectoryName | NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
        watch.Created += (s, e) => Soon(200); watch.Changed += (s, e) => Soon(200); watch.Deleted += (s, e) => Soon(200); watch.Error += (s, e) => Soon(200);
        watch.Renamed += (s, e) => { if (Path.GetDirectoryName(e.FullPath).Equals(root, StringComparison.OrdinalIgnoreCase)) lock (gate) named.Add(e.FullPath); Soon(20); };
        watch.EnableRaisingEvents = true;
        hand = new Thread(() => { foreach (Action a in jobs.GetConsumingEnumerable()) a(); }) { IsBackground = true, Name = "work" }; hand.Start();   // one job at a time, so the computer stays usable
        Look();
    }

    void Soon(int ms) { lock (gate) if (!closing) timer.Change(ms, Timeout.Infinite); }
    IEnumerable<string> Folders() { return Sub(root).Where(d => (File.GetAttributes(d) & FileAttributes.Hidden) == 0); }
    static string[] Sub(string d) { return Directory.Exists(d) ? Directory.GetDirectories(d) : new string[0]; }

    void Look()
    {
        lock (gate)
        {
            if (closing) return;
            bool again = false;
            try { foreach (string d in Folders()) again |= LookAt(d); }
            catch (IOException) { again = true; } catch (UnauthorizedAccessException) { again = true; }   // something moved while we looked
            if (again) timer.Change(700, Timeout.Infinite);
        }
    }

    bool LookAt(string dir)
    {
        List<Spell> spells = Spells.Read(Path.GetFileName(dir)); bool can = spells.Count > 0 && spells.All(s => s.Does != "cutout");
        List<string> files = Directory.GetFiles(dir).Where(Real).ToList(); Remembered(dir, files);
        // A brand new empty folder is probably still being named. Changing its icon now would interrupt the typing.
        if (can || named.Contains(dir) || files.Count > 0 || File.Exists(Path.Combine(dir, "desktop.ini")))
            Wear(dir, busy == dir ? Faces.Working : can ? Faces.For(spells[0]) : Faces.Unknown,
                can ? "I will " + string.Join(", and ", spells.Select(s => s.Says)) + ". Drop files in and look in \"done\"."
                : spells.Count > 0 ? "I understand \"" + spells.First(s => s.Does == "cutout").Says + "\", but I can't do that yet, so I do nothing." : "I don't understand this name, so I do nothing. Try other words.");
        if (!can) return false;

        var known = new HashSet<string>(Lines(dir)); Func<string, bool> old = key => known.Contains(key) || queued.Contains(dir + "|" + key);
        bool wait = false, join = spells.Any(s => s.Does == "merge"); string what = string.Join("+", spells.Select(s => s.Does + s.Label));
        foreach (string f in files.Where(f => !join || !IsPage(f)))
        {
            string key = what + "|" + Stamp(f); if (old(key)) continue;
            if (Settled(f)) Add(dir, key, Path.GetFileNameWithoutExtension(f), spells, new List<string> { f }); else wait = true;
        }
        List<string> pages = join ? Pages(files) : new List<string>();
        if (pages.Count > 1 || (pages.Count == 1 && Work.KindOf(pages[0]) == Kind.Photo))   // a single PDF has nothing to be joined to yet
        {
            string key = "all|" + string.Join("|", pages.Select(Stamp)), was;
            if (!before.TryGetValue(dir, out was) || was != key) { before[dir] = key; changed[dir] = DateTime.UtcNow; }
            // Pages arrive one after another, so give the last one a moment.
            if (!old(key)) { if (pages.Count(Settled) == pages.Count && DateTime.UtcNow - changed[dir] > TimeSpan.FromSeconds(2.5)) Add(dir, key, "All pages", spells, pages); else wait = true; }
        }
        return wait;
    }

    static bool IsPage(string f) { return Work.KindOf(f) == Kind.Photo || Work.KindOf(f) == Kind.Pdf; }
    static List<string> Pages(List<string> files) { return files.Where(IsPage).OrderBy(f => f, Comparer<string>.Create(StrCmpLogicalW)).ToList(); }   // page 2 before page 10, like Explorer

    static bool Real(string f)
    {
        var i = new FileInfo(f); string n = i.Name.ToLowerInvariant();
        return (i.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && i.Length > 0 && n != "desktop.ini" && n != "thumbs.db" && !n.StartsWith("~") && !NotYet.Contains(i.Extension.ToLowerInvariant());
    }

    static string Stamp(string f) { var i = new FileInfo(f); return i.Name + "|" + i.Length + "|" + i.LastWriteTimeUtc.Ticks; }

    // Has it finished arriving? The same twice in a row, and nobody is still writing to it.
    bool Settled(string f)
    {
        string now = Stamp(f), was; bool same = before.TryGetValue(f, out was) && was == now; before[f] = now; if (!same) return false;
        try { using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read)) return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
    }

    // ---- what has been done already: a small hidden list kept next to the results ----

    static string[] Lines(string dir) { string f = Path.Combine(dir, Done, Memory); return File.Exists(f) ? File.ReadAllLines(f) : new string[0]; }

    // Forget files that were taken away, so dropping one in again does it again.
    static void Remembered(string dir, List<string> files)
    {
        string[] have = Lines(dir); if (have.Length == 0) return;
        var stamps = new HashSet<string>(files.Select(Stamp)); string all = "all|" + string.Join("|", Pages(files).Select(Stamp));
        string[] keep = have.Where(l => l == all || stamps.Contains(l.Substring(l.IndexOf('|') + 1))).ToArray();
        if (keep.Length != have.Length) Save(dir, keep);
    }
    static void Save(string dir, IEnumerable<string> lines)
    {
        string f = Path.Combine(dir, Done, Memory); if (File.Exists(f)) File.SetAttributes(f, FileAttributes.Normal);
        File.WriteAllLines(f, lines); File.SetAttributes(f, FileAttributes.Hidden);
    }

    // ---- doing it ----

    void Add(string dir, string key, string name, List<Spell> spells, List<string> files)
    {
        queued.Add(dir + "|" + key); jobs.Add(() => Do(dir, key, name, spells, files));
    }

    void Do(string dir, string key, string name, List<Spell> spells, List<string> files)
    {
        string done = Path.Combine(dir, Done), work = Path.Combine(done, Temp), label = string.Concat(spells.Where(s => s.Label != "").Select(s => " - " + s.Label));
        lock (gate) { if (closing) return; busy = dir; }
        try
        {
            if (!files.All(File.Exists)) return;
            Look(); Directory.CreateDirectory(work);
            try
            {
                string made = files[0]; List<Spell> rest = spells;
                if (key.StartsWith("all|")) { made = Path.Combine(work, "joined.pdf"); Work.Join(files, made).GetAwaiter().GetResult(); rest = spells.Where(s => s.Does != "merge").ToList(); }
                made = Work.Run(made, rest, work).GetAwaiter().GetResult();
                File.Move(made, Free(done, name + label, Path.GetExtension(made)));
            }
            catch (Exception e)
            {
                if (!files.All(File.Exists)) return;
                string why = e is Sorry ? e.Message : e is IOException && (e.HResult & 0xFFFF) == 112 ? "The disk is full." : "Something went wrong that I did not expect. Windows said: " + e.Message.Trim();
                File.WriteAllText(Free(done, name + label + " - sorry", ".txt"), why + "\r\n\r\nYour original file is safe. Nothing was changed.\r\n", new UTF8Encoding(true));
            }
            lock (gate) Save(dir, Lines(dir).Concat(new[] { key }));
        }
        catch (IOException) { } catch (UnauthorizedAccessException) { }   // the folder itself went away
        finally
        {
            try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            lock (gate) { busy = null; queued.Remove(dir + "|" + key); }
            Soon(20);
        }
    }

    // Never on top of something that is already there.
    static string Free(string dir, string name, string ext)
    {
        string p = Path.Combine(dir, name + ext); for (int i = 2; File.Exists(p); i++) p = Path.Combine(dir, name + " (" + i + ")" + ext); return p;
    }

    void Wear(string dir, string face, string tip)
    {
        string now; if (worn.TryGetValue(dir, out now) && now == face + tip) return;
        Faces.Wear(dir, Faces.IconFile(icons, face), tip); worn[dir] = face + tip;
    }

    /// <summary>Puts every folder to sleep, so an icon never promises something while the program is not running.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            if (closing) return; closing = true; watch.Dispose(); timer.Dispose(); jobs.CompleteAdding();
            try { foreach (string d in Folders().Where(worn.ContainsKey)) Wear(d, Faces.Asleep, "Folderspell is not running. Start it and I will do whatever is waiting here."); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b);
}
