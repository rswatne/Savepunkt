using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

partial class Savepunkt
{
    static readonly HashSet<string> confirmedPolicies = new HashSet<string>(CI);
    sealed class LiveState
    {
        public string Seen, Saved;
        public DateTime Due;
        public bool Ready(string current, int seconds, DateTime now)
        {
            if (Seen == null) Saved = current;
            if (Seen != current) { Seen = current; Due = now.AddSeconds(seconds); }
            return Seen != Saved && now >= Due;
        }
    }
    static readonly Dictionary<string,LiveState> watches = new Dictionary<string,LiveState>(CI);
    static readonly Dictionary<string,string> liveWarnings = new Dictionary<string,string>(CI);
    static bool probing;
    static bool CanWatch()
    {
        return !occupied && !changingStore && !w.Dispatcher.HasShutdownStarted &&
            Get<Grid>("Main").IsEnabled && !System.Windows.Interop.ComponentDispatcher.IsThreadModal;
    }
    static string Fingerprint(Plan plan)
    {
        var lines = plan.Files.OrderBy(x => x, CI).Select(x => x + "\t" + plan.Lengths[x] + "\t" + File.GetLastWriteTimeUtc(x).Ticks);
        using (var input = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(string.Join("\n", lines.Concat(plan.Errors)))))
            return Hash(input);
    }
    static async void PollLive()
    {
        if (probing || !CanWatch()) return;
        probing = true;
        try
        {
            foreach (var file in Saved())
            {
                string key = Path.GetFileName(file);
                if (portable && !confirmedPolicies.Contains(key)) continue;
                try
                {
                    if (!File.Exists(Path.Combine(store, PolicyPath(file)))) continue;
                    var options = OptionsFor(file);
                    if (!options.Live) continue;
                    var p = ReadProfile(file);
                    if (options.Selection != RuleId(p)) throw new IOException("Review Protection settings after profile changes.");
                    LiveState state;
                    if (!watches.TryGetValue(key, out state)) watches[key] = state = new LiveState();
                    var scope = new Scope(p);
                    var plan = await Task.Run(() => scope.Scan());
                    string fingerprint = await Task.Run(() => Fingerprint(plan));
                    if (!CanWatch() || !watches.ContainsKey(key) || !File.Exists(file)) return;
                    if (!state.Ready(fingerprint, options.Delay, DateTime.UtcNow)) continue;
                    if (RuleId(ReadProfile(file)) != options.Selection || !OptionsFor(file).Live) continue;
                    state.Saved = fingerprint;
                    occupied = true;
                    Get<Grid>("Main").IsEnabled = false;
                    try
                    {
                        Say("Live backup   ·   " + p.Name);
                        var result = await Task.Run(() => ProfileBackup(file, p, plan, new Job(), "", true));
                        liveWarnings.Remove(key);
                        Say(p.Name + "   ·   " + result.Split('\n')[0]);
                    }
                    finally { occupied = false; Get<Grid>("Main").IsEnabled = true; }
                }
                catch (Exception ex)
                {
                    string last;
                    if (liveWarnings.TryGetValue(key, out last) && last == ex.Message) continue;
                    liveWarnings[key] = ex.Message;
                    Say("Live backup paused   ·   " + ex.Message);
                    if (tray != null && tray.Visible) tray.ShowBalloonTip(5000, "Live backup", ex.Message, System.Windows.Forms.ToolTipIcon.Warning);
                }
            }
        }
        catch (Exception ex) { Say("Live backup   ·   " + ex.Message); }
        finally { probing = false; }
    }
}
