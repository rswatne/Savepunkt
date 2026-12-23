using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using F = System.Windows.Forms;
partial class Savepunkt
{
    class Game
    {
        public string Store, Title, Id, Library;
        public override string ToString() { return Store + "   ·   " + Title; }
    }
    static string Acf(string text, string key)
    {
        return Regex.Match(text, "\"" + key + "\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase).Groups[1].Value;
    }
    static void ScanLibrary(string folder, string type, List<Game> games)
    {
        try
        {
            if (!Directory.Exists(folder) || LinkedParent(folder)) return;
            if (type == "Xbox")
            {
                foreach (string dir in Directory.GetDirectories(folder)) if (!Link(dir) && Directory.Exists(Path.Combine(dir, "Content"))) games.Add(new Game { Store = type, Title = Path.GetFileName(dir) });
                return;
            }
            if (type == "GOG")
            {
                foreach (string dir in Directory.GetDirectories(folder)) if (!Link(dir) && Directory.GetFiles(dir, "goggame-*.info").Any()) games.Add(new Game { Store = type, Title = Path.GetFileName(dir) });
                return;
            }
            foreach (var file in Directory.GetFiles(folder, type == "Steam" ? "appmanifest_*.acf" : "*.item")) try
                {
                    if (Link(file) || new FileInfo(file).Length > 4000000) continue;
                    string text = File.ReadAllText(file); var game = new Game { Store = type, Library = folder };
                    if (type == "Steam") { game.Title = Acf(text, "name"); game.Id = Acf(text, "appid"); }
                    else { var data = Json().Deserialize<Dictionary<string, object>>(text); game.Title = Convert.ToString(data["DisplayName"]); }
                    if (!string.IsNullOrWhiteSpace(game.Title)) games.Add(game);
                }
                catch { }
        }
        catch { }
    }
    static List<Game> Installed(string custom)
    {
        var result = new List<Game>();
        var roots = new HashSet<string>(CI);
        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        roots.Add(Path.Combine(pf, "Steam"));
        string steam = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (!string.IsNullOrEmpty(steam)) roots.Add(steam.Replace('/', '\\'));
        foreach (string root in roots.ToArray()) try
            {
                var vdf = Path.Combine(root, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf) && !Link(vdf)) foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s*\"([^\"]+)\""))
                    {
                        var p = m.Groups[1].Value.Replace(@"\\", @"\"); if (Regex.IsMatch(p, @"^[A-Za-z]:\\")) roots.Add(p);
                    }
            }
            catch { }
        foreach (var drive in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed))
        {
            ScanLibrary(Path.Combine(drive.Name, "XboxGames"), "Xbox", result);
            ScanLibrary(Path.Combine(drive.Name, "GOG Games"), "GOG", result);
        }
        ScanLibrary(Path.Combine(pf, @"GOG Galaxy\Games"), "GOG", result);
        ScanLibrary(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"), "Epic", result);
        if (custom != null) { roots.Add(custom); foreach (string type in new[] { "Epic", "Steam", "Xbox", "GOG" }) ScanLibrary(custom, type, result); }
        foreach (var root in roots) ScanLibrary(Path.Combine(root, "steamapps"), "Steam", result);
        return result.GroupBy(x => x.ToString(), CI).Select(x => x.First()).OrderBy(x => x.Title).ToList();
    }
    static async void Games(string extra)
    {
        var main = Get<Grid>("Main"); main.IsEnabled = false;
        try
        {
            Say("Reading local game manifests…"); var games = await Task.Run(() => Installed(extra));
            StackPanel b, a; var d = Sheet("Installed games", out b, out a);
            Note(b, games.Count + " possible installations   ·   Steam, Epic, GOG and Xbox", true);
            Note(b, "Select titles to look for matching save folders. Matches are added unchecked. Custom libraries can be scanned separately.");
            var list = new ListBox { Height = 260, SelectionMode = SelectionMode.Multiple, ItemsSource = games, Background = Paint("F4F7FF"), Foreground = Paint("19243F") }; b.Children.Add(list);
            Act(b, "Scan another library", () => { var folder = Pick(); if (folder != null) { d.Close(); w.Dispatcher.BeginInvoke(new Action(() => Games(folder))); } });
            Act(a, "Close", d.Close);
            Act(a, "Find saves", () =>
            {
                var chosen = list.SelectedItems.Cast<Game>().ToList(); if (chosen.Count == 0) throw new Exception("Select one or more games.");
                var names = new HashSet<string>(chosen.Select(x => x.Title), CI);
                var found = new HashSet<string>(titles.Where(x => names.Contains(x.Value) && x.Key.Contains("\\") && Directory.Exists(x.Key) && !LinkedParent(x.Key)).Select(x => x.Key), CI);
                foreach (var g in chosen.Where(x => x.Store == "Steam" && Regex.IsMatch(x.Id, @"^\d+$")))
                {
                    var users = Path.Combine(Path.GetDirectoryName(g.Library), "userdata");
                    if (Directory.Exists(users) && !LinkedParent(users)) foreach (string u in Directory.GetDirectories(users))
                        {
                            var remote = Path.Combine(u, g.Id, "remote"); if (Directory.Exists(remote) && !LinkedParent(remote)) found.Add(remote);
                        }
                }
                foreach (var path in found) Add(path, false);
                d.Close(); Say(found.Count + " possible save folders. Review before selecting. Try Save Detector for missing games.");
            }, true);
            Say(games.Count + " possible game installations."); d.ShowDialog();
        }
        catch (Exception ex) { Say(ex.Message); }
        finally { main.IsEnabled = true; }
    }
}
