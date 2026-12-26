using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;
using F = System.Windows.Forms;

partial class Savepunkt
{
    // True while this copy was started by Windows and the user has not opened it.
    static bool background;
    static bool scheduleRequested;

    // The latest planned time at or before now.
    static DateTime? Slot(Options o, DateTime now)
    {
        TimeSpan time;
        if ((o.Frequency != "Daily" && o.Frequency != "Weekly") || !TimeSpan.TryParseExact(o.Time, @"hh\:mm", null, out time)) return null;
        var slot = now.Date + time;
        if (slot > now) slot = slot.AddDays(-1);
        if (o.Frequency == "Weekly") while ((int)slot.DayOfWeek != o.Weekday) slot = slot.AddDays(-1);
        return slot;
    }
    static DateTime? NextRun(Options o, DateTime now)
    {
        var slot = Slot(o, now);
        return slot == null ? (DateTime?)null : slot.Value.AddDays(o.Frequency == "Weekly" ? 7 : 1);
    }
    static DateTime LastRun(Options o)
    {
        DateTime time;
        return DateTime.TryParseExact(o.LastRun, "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out time) ? time : DateTime.MinValue;
    }
    static bool ProfilesDue(Options o, DateTime now, bool login)
    {
        if (!o.ByProfile) return false;
        if (o.Frequency == "At sign-in") return login;
        var slot = Slot(o, now);
        return slot != null && LastRun(o) < slot && (o.CatchUp || now - slot.Value < TimeSpan.FromMinutes(15));
    }
    static string[] ScheduledFiles(Options o)
    {
        return Saved().Where(x => o.AllProfiles || (o.Profiles ?? new List<string>()).Contains(Path.GetFileName(x), CI)).ToArray();
    }
    static string ScheduleSummary(Options o)
    {
        if (o.Frequency == "Off") return "Schedule off";
        string text = o.Frequency + (o.Frequency == "Weekly" ? " on " + (DayOfWeek)o.Weekday : "") + (o.Frequency == "At sign-in" ? "" : " at " + o.Time);
        return !o.ByProfile ? text : text + (o.AllProfiles ? " for all profiles" : " for selected profiles");
    }
    enum RunState { Copied, Unchanged, Waiting, Problem }
    // Unchanged profiles are skipped, so a daily schedule does not fill the drive.
    static RunState RunScheduled(string file, out string message)
    {
        message = Path.GetFileName(file);
        try
        {
            var p = ReadProfile(file); message = p.Name;
            var status = QuickStatus(file, p);
            if (status.State == Shield.Protected) return RunState.Unchanged;
            // Drives that are away get their copy when they are connected again.
            foreach (var target in status.Away) MarkWaiting(file, target);
            if (status.Fix == Fix.Check && status.Away.Length > 0) return RunState.Waiting;
            if (status.Fix != Fix.BackUp) { message += ": " + status.Message; return RunState.Problem; }
            ProfileBackup(file, p, new Scope(p).Scan(), new Job(), "", true, status.Stale);
            return RunState.Copied;
        }
        catch (Exception ex) { message += ": " + ex.Message.Replace("\n", " "); return RunState.Problem; }
    }
    static async void RunProfileSchedule(DateTime now)
    {
        var panel = Get<Grid>("Main"); occupied = true; panel.IsEnabled = false;
        var problems = new List<string>(); int copied = 0, same = 0, waiting = 0;
        try
        {
            CheckStorage();
            // Saved first, so a crash does not repeat the same run forever.
            var slot = Slot(prefs, now) ?? now;
            prefs.LastRun = (slot > DateTime.Now ? slot : DateTime.Now).ToString("s", CultureInfo.InvariantCulture); SaveOptions();
            var files = ScheduledFiles(prefs);
            if (files.Length == 0) problems.Add("No scheduled profiles were found.");
            foreach (var file in files)
            {
                Say("Scheduled backup   ·   " + (copied + same + waiting + problems.Count + 1) + " of " + files.Length);
                string message = null;
                var state = await Task.Run(() => RunScheduled(file, out message));
                if (state == RunState.Copied) copied++; else if (state == RunState.Unchanged) same++; else if (state == RunState.Waiting) waiting++; else problems.Add(message);
            }
            scheduleStatus = "Scheduled backup   ·   " + copied + " backed up   ·   " + same + " unchanged" + (waiting == 0 ? "" : "   ·   " + waiting + " waiting for a drive") + (problems.Count == 0 ? "" : "   ·   " + problems.Count + " need attention\n" + string.Join("\n", problems));
        }
        catch (Exception e) { problems.Add(e.Message); scheduleStatus = "Schedule stopped · " + e.Message; }
        finally
        {
            prefs.LastResult = scheduleStatus;
            try { SaveOptions(); } catch { scheduleStatus += " · Schedule state could not be saved."; }
            Say(scheduleStatus.Split('\n')[0]); panel.IsEnabled = true; occupied = false;
        }
        if (tray != null && tray.Visible && (problems.Count > 0 || !background))
            tray.ShowBalloonTip(6000, "Savepunkt", scheduleStatus.Length > 250 ? scheduleStatus.Substring(0, 250) + "…" : scheduleStatus, problems.Count > 0 ? F.ToolTipIcon.Warning : F.ToolTipIcon.Info);
        if (!background) return;
        if (problems.Count > 0) await Task.Delay(10000);
        if (background) EndBackground();
    }
    static void StartBackground()
    {
        // Windows may start the task a moment early.
        var now = DateTime.Now.AddSeconds(30);
        if (portable || !ProfilesDue(prefs, now, false)) { EndBackground(); return; }
        tray.Visible = true; RunProfileSchedule(now);
    }
    static void EndBackground()
    {
        // Someone opening Savepunkt now waits for this copy and then starts normally.
        if (instance != null) instance.StopListening();
        tray.Visible = false; tray.Dispose();
        w.Dispatcher.BeginInvokeShutdown(System.Windows.Threading.DispatcherPriority.Background);
    }
}
