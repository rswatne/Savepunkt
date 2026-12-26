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
    static string SelectionId(string exclusions, bool smart)
    {
        var profile = CurrentProfile(activeName);
        var data = Json().Serialize(new { profile.Target, Paths = profile.Paths.OrderBy(x => x, CI), Rules = profile.Rules.OrderBy(x => x.Key, CI).Select(x => new { x.Key, x.Value }), Filters = profile.Filters.OrderBy(x => x.Key, CI).Select(x => new { x.Key, Files = x.Value.OrderBy(y => y, CI) }), Projects = profile.ProjectRoots.OrderBy(x => x, CI), Special = profile.SpecialRoots.OrderBy(x => x, CI), exclusions, smart });
        if (profile.DirectFiles.Length > 0) data += Json().Serialize(profile.DirectFiles.OrderBy(x => x, CI));
        using (var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(data))) return Hash(stream);
    }
    static bool Due(Options o, DateTime now, bool login)
    {
        if (o.Frequency == "At sign-in") return login;
        if (o.Frequency != "Daily" && o.Frequency != "Weekly") return false;
        TimeSpan time;
        return TimeSpan.TryParseExact(o.Time, @"hh\:mm", null, out time) && now.TimeOfDay >= time && o.Last != now.ToString("yyyyMMdd") && (o.Frequency == "Daily" || (int)now.DayOfWeek == o.Weekday);
    }
    const string StartupName = "SavepunktScheduledBackup";
    static void LoginOption(bool on)
    {
        if (portable) return;
        using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
        {
            string command = "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --scheduled";
            if (on) key.SetValue(StartupName, command);
            else if (CI.Equals(key.GetValue(StartupName) as string, command)) key.DeleteValue(StartupName, false);
        }
    }
    static bool atLogin;
    static async void Scheduled()
    {
        if (prefs.ByProfile)
        {
            if (!CanWatch()) return;
            var now = DateTime.Now; bool due = ProfilesDue(prefs, scheduleRequested ? now.AddSeconds(30) : now, atLogin);
            scheduleRequested = atLogin = false;
            if (due) RunProfileSchedule(now.AddSeconds(30));
            return;
        }
        if (occupied || changingStore || !Due(prefs, DateTime.Now, atLogin) || !Get<Grid>("Main").IsEnabled || System.Windows.Interop.ComponentDispatcher.IsThreadModal) return;
        bool login = atLogin; atLogin = false;
        var panel = Get<Grid>("Main"); occupied = true; panel.IsEnabled = false;
        try
        {
            CheckStorage();
            if (portable && login) throw new IOException("Sign-in backup is unavailable in portable mode.");
            if (SelectionId(prefs.Exclude, prefs.Smart) != prefs.Selection) throw new IOException("Selection changed. Save your schedule again.");
            string[] roots = Selected(); string target = dest;
            if (roots.Length == 0 || !Directory.Exists(target)) throw new IOException("Check sources and destination.");
            Say("Preparing scheduled backup…");
            var plan = await Task.Run(() => Prepare(roots)); string problem = Problem(plan, target);
            if (problem != "" || plan.Errors.Count > 0) throw new IOException(problem != "" ? problem : "Some sources are unavailable.");
            var job = new Job();
            string result = await Task.Run(() => Copy(target, roots, t => { }, true, plan, job));
            scheduleStatus = result.Split('\n')[0]; Record(job.Root, "Scheduled · " + scheduleStatus, job.VerifiedBytes);
        }
        catch (Exception e) { scheduleStatus = "Schedule stopped · " + e.Message; }
        finally
        {
            prefs.Last = DateTime.Now.ToString("yyyyMMdd");
            try { SaveOptions(); } catch { scheduleStatus += " · Schedule state could not be saved."; }
            Say(scheduleStatus); panel.IsEnabled = true; occupied = false;
            if (tray != null && tray.Visible) tray.ShowBalloonTip(4000, "Savepunkt", scheduleStatus, F.ToolTipIcon.Info);
        }
    }
}
