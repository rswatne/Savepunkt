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
    public class Options
    {
        public bool Smart, Tray, CloseToTray, StartWithWindows, StartHidden;
        public bool Updates = true, GuideShown;
        public string Exclude = "", Time = "18:00", Frequency = "Off", Last = "", Selection = "";
        public int Weekday = 1, Keep = 5;
        // Schedules from development versions have ByProfile off and keep using the active selection.
        public bool ByProfile, AllProfiles = true, Background = true, CatchUp = true;
        public List<string> Profiles = new List<string>();
        public List<DriveRule> DriveRules = new List<DriveRule>();
        public string LastRun = "", LastResult = "";
    }
    static Options prefs = new Options();
    static string scheduleStatus = "";
    static bool occupied;
    static readonly StringComparer CI = StringComparer.OrdinalIgnoreCase;
    static string ConfigFile { get { return Path.Combine(store, "options.json"); } }
    static void SaveOptions() { WriteLocal("options.json", Json().Serialize(prefs)); }
    static void ReadOptions()
    {
        try { if (File.Exists(ConfigFile) && !Link(ConfigFile)) prefs = Json().Deserialize<Options>(File.ReadAllText(ConfigFile)) ?? new Options(); }
        catch { Say("Could not read backup options. Scheduling is off."); prefs = new Options(); }
    }
    static Regex[] Patterns(string text)
    {
        return (text ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim().Replace('/', '\\').Trim('\\')).Where(x => x != "").Select(x => new Regex(@"(?:^|\\)" + Regex.Escape(x).Replace(@"\*", @"[^\\]*").Replace(@"\?", @"[^\\]") + @"(?:\\|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200))).ToArray();
    }
}
