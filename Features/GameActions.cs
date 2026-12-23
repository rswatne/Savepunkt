using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using System.Threading.Tasks;

partial class Savepunkt
{
    static void NamedCopy(Window owner, string file, Profile profile)
    {
        StackPanel b,a; var d = Sheet("Save snapshot", out b, out a); d.Owner = owner; d.Height = 350;
        var title = LabeledInput(b, "Snapshot name", "");
        Note(b, profile.Target + "\nIncludes any extra destinations. Named snapshots are protected from Smart Cleanup.");
        Act(a, "Cancel", d.Close);
        Act(a, "Save snapshot", () => {
            var text = title.Text.Trim();
            if (text.Length == 0 || text.Any(char.IsControl)) throw new IOException("Enter a snapshot name.");
            d.Close();
            RunTool(owner, "Save snapshot", j => ProfileBackup(file, profile, new Scope(profile).Scan(), j, text).Split('\n').ToList());
        }, true);
        d.ShowDialog();
    }
    static void LaunchGame(Window owner, string file, Profile p)
    {
        ExitRule rule;
        if (!rulesByProfile.TryGetValue(Path.GetFileName(file), out rule) || rule.Selection != RuleId(p))
            throw new IOException("Set an exit rule for this game first.");
        string exe = rule.Program;
        if (!File.Exists(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || LinkedParent(exe) || GameRunning(exe) != false)
            throw new IOException("Choose a trusted, local game executable that is not running.");
        if (MessageBox.Show(owner, "Back up to " + p.Target + " and any extra destinations, then launch this program?\n\n" + exe +
            "\n\nOnly run a game you trust. Leave Savepunkt open for the exit backup.", "Launch game", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        bool copied = false;
        RunTool(owner, "Before launch", j => {
            string result = ProfileBackup(file, p, new Scope(p).Scan(), j, "", true);
            j.Check(); copied = true;
            return new System.Collections.Generic.List<string> { "Backup verified. Close this dialog to launch.", result };
        });
        if (!copied) return;
        approvedRules.Add(Path.GetFileName(file));
        using (var child = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) }))
            rule.Running = child != null;
        owner.Close();
    }
    static string CachedArt(string cache, string id)
    {
        if (string.IsNullOrEmpty(id) || !id.All(char.IsDigit) || !Directory.Exists(cache) || LinkedParent(cache)) return null;
        var folder = Path.Combine(cache, id);
        var files = Directory.GetFiles(cache, id + "_library_600x900*").AsEnumerable();
        if (Directory.Exists(folder) && !Link(folder))
            files = Directory.GetFiles(folder, "library_600x900*").Concat(Directory.GetFiles(folder, "header.*")).Concat(files);
        return files.FirstOrDefault(f => !Link(f) && new FileInfo(f).Length < 16000000 &&
            new[]{".jpg",".jpeg",".png"}.Contains(Path.GetExtension(f),CI));
    }
    static async void MatchArtwork(Window owner, Button button, Action refresh)
    {
        button.IsEnabled = false;
        try
        {
            var steam = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string ??
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
            var games = await Task.Run(() => Installed(null).Where(g => g.Store == "Steam").ToArray());
            if (!owner.IsLoaded) return;
            int count = 0;
            foreach (var file in Saved())
            {
                var p = ReadProfile(file); if (File.Exists(p.CoverFile)) continue;
                var match = games.FirstOrDefault(g => CI.Equals(g.Title.Trim(),p.Name.Trim()));
                if (match == null) continue;
                var art = CachedArt(Path.Combine(steam,@"appcache\librarycache"), match.Id);
                if (art != null) { p.CoverFile = art; StoreProfile(p,file); count++; }
            }
            refresh(); MessageBox.Show(owner, count + " covers matched by profile name from the local Steam cache.", "Automatic covers");
        }
        catch (Exception ex) { if (owner.IsLoaded) MessageBox.Show(owner,ex.Message,"Automatic covers"); }
        finally { button.IsEnabled = true; }
    }
}
