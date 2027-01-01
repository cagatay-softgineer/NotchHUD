using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;

namespace NotchHUD;

/// <summary>The last step of an update, for real: the script that puts new files in place, in folders with awkward names, and who may touch them.</summary>
static class UpdateTestsMain
{
    static int ok, bad;
    static void Is(bool c, string what)
    {
        if (c) ok++;
        else { bad++; Console.WriteLine("FAIL " + what); }
    }

    static bool Same(string a, string b) => File.Exists(a) && File.Exists(b) && File.ReadAllBytes(a).AsSpan().SequenceEqual(File.ReadAllBytes(b));

    /// <summary>The script starts the program at its end, so the file may be in use for a moment.</summary>
    static void Put(string from, string to)
    {
        // On GitHub it once took longer than five seconds: said, with what runs from there.
        var since = Stopwatch.StartNew();
        for (bool told = false; ; Thread.Sleep(100))
            try
            {
                File.Copy(from, to, true);
                if (told) Console.WriteLine($"  free after {since.Elapsed.TotalSeconds:0.0} s");
                return;
            }
            catch (IOException) when (since.Elapsed.TotalSeconds < 40)
            {
                if (told || since.Elapsed.TotalSeconds < 5) continue;
                told = true;
                Console.WriteLine($"  still in use after 5 s: {to}; programs called NotchHUD: {string.Join(", ", Process.GetProcessesByName("NotchHUD").Select(p => p.Id))}");
            }
    }

    static void Run(string script, string text)
    {
        File.WriteAllText(script, text, new System.Text.UTF8Encoding(true));
        using var p = Process.Start(new ProcessStartInfo(Updater.PowerShell, $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{script}\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(script)! })!;
        Is(p.WaitForExit(60_000), "the script ends");
    }

    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Config.ReadOnly = true;
        string sys = Environment.SystemDirectory, small = Path.Combine(sys, "hostname.exe"), other = Path.Combine(sys, "whoami.exe");
        Is(File.Exists(Updater.PowerShell) && Path.IsPathFullyQualified(Updater.PowerShell), "PowerShell by its whole path");
        const int Gone = 999_999_1; // no program has this number: they are multiples of four
        foreach (string name in new[] { "plain", "with spaces", "Bob's Games", "Bob’s ‘Games’", "Çağrı Übung ñ 日本", "[brackets] & $(dollar) `tick" })
        {
            // The folder of the update has a name of ours; the one of the program can have any.
            string at = Path.Combine(Log.Folder, name), work = Path.Combine(name.Contains('[') ? Path.Combine(Log.Folder, "ours") : at, "update"), target = Path.Combine(at, "app"), exe = Path.Combine(target, "NotchHUD.exe");
            Directory.CreateDirectory(work); Directory.CreateDirectory(target);
            // one file in the place of another
            Put(other, exe);
            string download = Path.Combine(work, "download.exe");
            File.Copy(small, download, true);
            Run(Path.Combine(work, "install.ps1"), Updater.Script(Updater.Kind.Portable, download, null, target, exe, work, Gone, "v9.8.7"));
            Is(Same(small, exe), $"{name}: the portable program is replaced");
            Is(Updater.LastResult(work, new Version(9, 8, 7)) is { Ok: true, Text: "v9.8.7" }, $"{name}: and says so: {Updater.LastResult(work, new Version(9, 8, 7))}");
            // a folder of files over another
            Put(other, exe);
            string files = Path.Combine(work, "files");
            Directory.CreateDirectory(Path.Combine(files, "lang"));
            File.Copy(small, Path.Combine(files, "NotchHUD.exe"), true);
            File.WriteAllText(Path.Combine(files, "lang", "x.json"), "{}");
            File.WriteAllText(Path.Combine(target, "mine.txt"), "stays");
            Run(Path.Combine(work, "install.ps1"), Updater.Script(Updater.Kind.Zip, download, files, target, exe, work, Gone, "v9.8.7"));
            Is(Same(small, exe) && File.Exists(Path.Combine(target, "lang", "x.json")) && File.Exists(Path.Combine(target, "mine.txt")), $"{name}: the unpacked files are in place, others stay");
        }

        // an installer that fails is told, and the old program starts again
        {
            string work = Path.Combine(Log.Folder, "fails"), exe = Path.Combine(work, "NotchHUD.exe");
            Directory.CreateDirectory(work);
            File.Copy(small, exe, true);
            File.WriteAllText(Path.Combine(work, "expected.txt"), "v9.9.9");
            Run(Path.Combine(work, "install.ps1"), Updater.Script(Updater.Kind.Installed, Path.Combine(sys, "find.exe"), null, work, exe, work, Gone, "v9.9.9"));
            var r = Updater.LastResult(work, new Version(3, 0, 0));
            Is(r is { Ok: false } f && f.Text.Contains("setup exited"), "a failed installer: " + r);
            // a name of a version cannot smuggle in a command
            string script = Updater.Script(Updater.Kind.Portable, "a", null, "b", "c", work, 1, "v1.0.0-'; Remove-Item x; '");
            Is(script.Contains("'installed v1.0.0-''; Remove-Item x; '''"), "the name of a version is only text");
            string starts = Updater.Script(Updater.Kind.Installed, "a", null, @"C:\Program Files\NotchHUD", @"C:\Program Files\NotchHUD\NotchHUD.exe", work, 1, "v1.0.0");
            Is(starts.Contains(@"-WorkingDirectory 'C:\Program Files\NotchHUD'"), "the new version starts in its own folder, not in the one of the update");
        }

        // ---- the folder it happens in
        using var me = WindowsIdentity.GetCurrent();
        bool admin = new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator);
        var everyone = new SecurityIdentifier(WellKnownSidType.WorldSid, null);
        if (!admin)
        {
            Console.WriteLine("not an administrator: who may write to the folder is only tried on GitHub");
            Is(Updater.WorkFolder.StartsWith(Log.Folder), "without rights it stays with the user");
            string w = Updater.Prepare(Updater.WorkFolder);
            Is(Directory.Exists(w) && !Directory.EnumerateFileSystemEntries(w).Any(), "an empty folder");
            Is(!Updater.OnlyAdmins(new DirectoryInfo(w)), "which is not taken for a safe one");
            // NotchHUD started by the last update may be in the folder: that does not stop the next one.
            string inside = Directory.CreateDirectory(Path.Combine(w, "files", "lang")).FullName, before = Environment.CurrentDirectory;
            Environment.CurrentDirectory = inside;
            try
            {
                w = Updater.Prepare(Updater.WorkFolder);
                Is(Directory.Exists(w) && !Directory.EnumerateFileSystemEntries(w).Any(), "emptied while this program was in it");
                Is(!Environment.CurrentDirectory.StartsWith(w, StringComparison.OrdinalIgnoreCase), "and it left the folder: " + Environment.CurrentDirectory);
            }
            catch (IOException ex) { Is(false, "emptied while this program was in it: " + ex.Message); }
            finally { Environment.CurrentDirectory = before; }
        }
        else
        {
            string root = Path.GetDirectoryName(Updater.WorkFolder)!;
            Is(root.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)), "with rights it is outside the user's folders");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            string w = Updater.Prepare(Updater.WorkFolder);
            Is(Updater.OnlyAdmins(new DirectoryInfo(root)), "made by us: only administrators");
            File.WriteAllText(Path.Combine(w, "x.txt"), "x");
            var rules = new FileInfo(Path.Combine(w, "x.txt")).GetAccessControl().GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().Select(r => ((SecurityIdentifier)r.IdentityReference).Value).Distinct().Order();
            Is(rules.SequenceEqual(new[] { "S-1-5-18", "S-1-5-32-544" }), "and so is a file in it: " + string.Join(", ", rules));
            // somebody was there first
            Directory.Delete(root, true);
            Directory.CreateDirectory(Path.Combine(root, "update"));
            File.WriteAllText(Path.Combine(root, "planted.txt"), "x");
            var open = new DirectoryInfo(root).GetAccessControl();
            open.AddAccessRule(new(everyone, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            new DirectoryInfo(root).SetAccessControl(open);
            Is(!Updater.OnlyAdmins(new DirectoryInfo(root)), "a folder open to all is seen as such");
            Updater.Prepare(Updater.WorkFolder);
            Is(Updater.OnlyAdmins(new DirectoryInfo(root)) && !File.Exists(Path.Combine(root, "planted.txt")), "and replaced by one of our own");
            // or left a link to another place
            Directory.Delete(root, true);
            string elsewhere = Path.Combine(Log.Folder, "elsewhere");
            Directory.CreateDirectory(elsewhere);
            File.WriteAllText(Path.Combine(elsewhere, "precious.txt"), "x");
            using (var p = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{root}\" \"{elsewhere}\"") { UseShellExecute = false, CreateNoWindow = true })!) p.WaitForExit();
            Is(new DirectoryInfo(root).Attributes.HasFlag(FileAttributes.ReparsePoint), "a link lies in wait");
            Updater.Prepare(Updater.WorkFolder);
            Is(Updater.OnlyAdmins(new DirectoryInfo(root)) && File.Exists(Path.Combine(elsewhere, "precious.txt")), "the link goes, what it pointed to stays");
            Directory.Delete(root, true);
        }

        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }
}
