using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Savepunkt
{
    public class ExitRule
    {
        public string Program, Selection;
        public bool Running { get; set; }
        public bool Pending { get; set; }
        public bool Observe(bool active)
        {
            if (Running && !active) Pending = true;
            if (active) Pending = false;
            Running = active; return Pending;
        }
    }
    static Dictionary<string, ExitRule> rulesByProfile = new Dictionary<string, ExitRule>(StringComparer.OrdinalIgnoreCase);

    static string RuleId(Profile p)
    {
        var payload = Json().Serialize(new { p.Paths, p.Target, p.Rules, p.DirectFiles, p.Filters, p.ProjectRoots, p.SpecialRoots, prefs.Exclude, prefs.Smart });
        using (var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(payload))) return Hash(stream);
    }
    static void ReadRules()
    {
        string path = Path.Combine(store, "game-exits.json");
        try
        {
            if (!File.Exists(path) || Link(path)) return;
            var savedRules = Json().Deserialize<Dictionary<string, ExitRule>>(File.ReadAllText(path));
            foreach (var kv in savedRules)
            {
                if (!kv.Key.StartsWith("profil-") || kv.Key != Path.GetFileName(kv.Key) || !kv.Key.EndsWith(".json") || kv.Value == null || string.IsNullOrEmpty(kv.Value.Program)) continue;
                rulesByProfile[kv.Key] = new ExitRule { Program = kv.Value.Program, Selection = kv.Value.Selection };
            }
        }
        catch { rulesByProfile.Clear(); Say("Could not read game exit rules."); }
    }
    static void WriteRule(string file, ExitRule rule)
    {
        var updated = new Dictionary<string, ExitRule>(rulesByProfile, CI);
        string key = Path.GetFileName(file); if (rule == null) updated.Remove(key); else updated[key] = rule;
        WriteLocal("game-exits.json", Json().Serialize(updated)); rulesByProfile = updated;
    }
    static void ForgetRule(string file) { if (rulesByProfile.ContainsKey(Path.GetFileName(file))) WriteRule(file, null); }
    static bool? GameRunning(string program)
    {
        bool unknown = false;
        foreach (var proc in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(program))) using (proc)
            {
                try { if (CI.Equals(proc.MainModule.FileName, program)) return true; } catch { unknown = true; }
            }
        return unknown ? (bool?)null : false;
    }
    static async void WatchGames()
    {
        if (changingStore) return;
        foreach (var item in rulesByProfile)
        {
            if (portable && !approvedRules.Contains(item.Key)) continue;
            try { var state = GameRunning(item.Value.Program); if (state.HasValue) item.Value.Observe(state.Value); } catch { }
        }
        if (occupied || !Get<Grid>("Main").IsEnabled || System.Windows.Interop.ComponentDispatcher.IsThreadModal) return;
        foreach (var pair in rulesByProfile.ToArray())
        {
            var rule = pair.Value;
            if (!rule.Pending || (portable && !approvedRules.Contains(pair.Key))) continue;
            try
            {
                bool? running = GameRunning(rule.Program); if (!running.HasValue || !rule.Observe(running.Value)) continue;
                rule.Pending = false;
                occupied = true; Get<Grid>("Main").IsEnabled = false;
                var profile = ReadProfile(Path.Combine(store, pair.Key));
                if (RuleId(profile) != rule.Selection) throw new IOException("Selection or options changed. Confirm the exit rule again.");
                Say("Backing up " + profile.Name + " after exit…");
                var result = await Task.Run(() => ProfileBackup(pair.Key, profile, new Scope(profile).Scan(), new Job(), "", true));
                Say(profile.Name + "   ·   " + result.Split('\n')[0]);
                if (tray != null && tray.Visible) tray.ShowBalloonTip(4500, "Savepunkt", result.Split('\n')[0], System.Windows.Forms.ToolTipIcon.Info);
            }
            catch (Exception e) {
                Say("Exit rule stopped · " + e.Message);
                if (tray != null && tray.Visible) tray.ShowBalloonTip(5000, "Exit backup stopped", e.Message, System.Windows.Forms.ToolTipIcon.Warning);
            }
            finally { if (occupied) { occupied = false; Get<Grid>("Main").IsEnabled = true; } }
        }
    }
    static HashSet<string> approvedRules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static void ExitOptions(Window owner, Panel panel, string file, Profile p, Action refresh)
    {
        string key = Path.GetFileName(file); ExitRule rule;
        if (rulesByProfile.TryGetValue(key, out rule))
        {
            string status = RuleId(p) != rule.Selection ? "Needs confirmation" : portable && !approvedRules.Contains(key) ? "Paused on this PC" : "On exit";
            Note(panel, status + "   ·   " + rule.Program);
        }
        var row = panel;
        Act(row, "Set exit rule", () =>
        {
            if (!Directory.Exists(p.Target) || new Scope(p).Roots.Length == 0) throw new IOException("Save a selection and destination first.");
            var choose = new Microsoft.Win32.OpenFileDialog { Filter = "Game executable|*.exe", Title = "Choose a game to watch. Launching requires separate confirmation." };
            if (choose.ShowDialog(owner) != true) return;
            if (MessageBox.Show(owner, "Back up " + p.Name + " to\n" + p.Target + "\nafter the last instance of\n" + choose.FileName + "\nexits? Leave Savepunkt running. Portable rules need confirmation each session.", "Automatic backup", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            WriteRule(file, new ExitRule { Program = choose.FileName, Selection = RuleId(p), Running = GameRunning(choose.FileName) == true }); approvedRules.Add(key); refresh();
        });
        if (rule != null) Act(row, "Remove rule", () => { ForgetRule(file); refresh(); });
    }
}
