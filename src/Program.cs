using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Folderspell")]
[assembly: AssemblyProduct("Folderspell")]
[assembly: AssemblyDescription("Name a folder. It obeys.")]
[assembly: AssemblyVersion("0.1.0.0")]

static class Program
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string[] Starters = { "small enough for Discord", "just the audio", "make it a gif", "no sound", "remove location", "no background", "copy the text", "all into one pdf" };

    [STAThread]
    static void Main(string[] args)
    {
        string root = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Folderspell"));
        bool first; using (new Mutex(true, "Folderspell " + root.ToLowerInvariant().Replace('\\', '/'), out first))
        {
            if (!first) { Show(root); return; }
            bool fresh = !Directory.Exists(root);
            if (fresh) { foreach (string s in Starters) Directory.CreateDirectory(Path.Combine(root, s)); File.WriteAllText(Path.Combine(root, "Names to try.txt"), Names); }
            using (var keeper = new Keeper(root)) using (Bitmap b = Faces.Draw("folderspell", 32)) using (var tray = new NotifyIcon { Text = "Folderspell", Icon = Icon.FromHandle(b.GetHicon()), Visible = true })
            {
                var menu = new ContextMenuStrip();
                menu.Items.Add("Open my Folderspell folder", null, (s, e) => Show(root));
                menu.Items.Add("Names to try", null, (s, e) => { string f = Path.Combine(root, "Names to try.txt"); if (!File.Exists(f)) File.WriteAllText(f, Names); Show(f); });
                var auto = new ToolStripMenuItem("Start with Windows") { CheckOnClick = true, Checked = StartsWithWindows() };
                auto.Click += (s, e) => StartWithWindows(auto.Checked, args.Length > 0 ? root : null); menu.Items.Add(auto);
                menu.Items.Add(new ToolStripSeparator()); menu.Items.Add("Quit", null, (s, e) => Application.Exit());
                tray.ContextMenuStrip = menu; tray.DoubleClick += (s, e) => Show(root);
                SystemEvents.SessionEnding += (s, e) => keeper.Dispose();
                if (fresh) Show(root);
                Application.Run(); tray.Visible = false;
            }
        }
    }

    static void Show(string path) { try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception) { } }

    static bool StartsWithWindows() { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Folderspell") != null; }
    static void StartWithWindows(bool on, string root)
    {
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            if (on) k.SetValue("Folderspell", "\"" + Application.ExecutablePath + "\"" + (root == null ? "" : " \"" + root + "\"")); else k.DeleteValue("Folderspell", false);
    }

    const string Names =
@"NAMES TO TRY
Make a folder in here and call it what you want done. These are only examples; say it your own way.
Green means I understood. A grey question mark means I did not, and I do nothing.

Videos     small enough for Discord  |  under 8 MB  |  just the audio  |  no sound
           make it a gif  |  vertical for TikTok  |  2x  |  1.5x
Photos     no background  |  white background  |  make smaller  |  small enough for email
           heic to jpg  |  png  |  black and white  |  crop for tiktok size
Private    remove location  (photos and videos)
Paper      copy the text  |  all into one pdf  |  to pdf
Together   no sound and under 8 MB  |  vertical and small

Results go into ""done"". Your own files are only ever read, never changed.
";
}
