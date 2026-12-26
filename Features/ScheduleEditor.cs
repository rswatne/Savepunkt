using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class Savepunkt
{
    const string EveryProfile = "All saved profiles", SomeProfiles = "Selected profiles", ActiveSelection = "Current selection on the Backup page";
    static bool EditSchedule(Window owner) { var d = ScheduleWindow(SaveSchedule); d.Owner = owner; return d.ShowDialog() == true; }
    static Window ScheduleWindow(Func<Options, bool> save)
    {
        StackPanel b, a; var d = Sheet("Schedule", out b, out a); d.Height = Math.Min(730, SystemParameters.WorkArea.Height);
        Note(b, "When", true);
        var frequency = Choice(b, portable ? new[] { "Off", "Daily", "Weekly" } : new[] { "Off", "Daily", "Weekly", "At sign-in" }, prefs.Frequency);
        var day = Choice(b, Enum.GetNames(typeof(DayOfWeek)), ((DayOfWeek)prefs.Weekday).ToString());
        var hour = new TextBox { Text = prefs.Time, Padding = new Thickness(8), Background = Paint("F4F7FF"), Foreground = Paint("19243F"), CaretBrush = Paint("19243F"), ToolTip = "24-hour time, for example 18:30" }; b.Children.Add(hour);
        System.Windows.Automation.AutomationProperties.SetName(hour, "Time");
        var rest = new StackPanel(); b.Children.Add(rest);
        Title(rest, "What to back up", "Saved profiles can run while Savepunkt is closed, and unchanged ones are skipped. The current selection only runs while Savepunkt is open.");
        var notes = new StackPanel(); var profiles = ProfileList(notes);
        bool active = prefs.Frequency != "Off" && !prefs.ByProfile;
        var what = Choice(rest, new[] { EveryProfile, SomeProfiles, ActiveSelection }, active || profiles.Count == 0 ? ActiveSelection : prefs.ByProfile && !prefs.AllProfiles ? SomeProfiles : EveryProfile);
        var list = new StackPanel(); rest.Children.Add(list);
        foreach (var pair in profiles)
        {
            var key = Path.GetFileName(pair.Key);
            Field(list, pair.Value.Name, (prefs.Profiles ?? new List<string>()).Contains(key, CI)).Tag = key;
        }
        var whatHint = Note(rest, "");
        var timing = new StackPanel(); rest.Children.Add(timing);
        Note(timing, "If Savepunkt is closed or the PC is off", true);
        var hidden = Field(timing, "Run when Savepunkt is closed", prefs.Background && !portable); hidden.IsEnabled = !portable;
        var late = Field(timing, "Catch up after a missed time", prefs.CatchUp);
        Note(timing, portable ? "Portable schedules run only while Savepunkt is open and must be enabled again after restarting." : "Uses Windows Task Scheduler while you are signed in. Keep the program in place, or save the schedule again after moving it.");
        if (!string.IsNullOrEmpty(prefs.LastResult) && prefs.ByProfile) { Note(b, "Last run", true); Note(b, prefs.LastResult); }
        Action refresh = () =>
        {
            string f = frequency.SelectedItem as string, w = what.SelectedItem as string;
            day.Visibility = f == "Weekly" ? Visibility.Visible : Visibility.Collapsed;
            hour.Visibility = f == "Daily" || f == "Weekly" ? Visibility.Visible : Visibility.Collapsed;
            rest.Visibility = f == "Off" ? Visibility.Collapsed : Visibility.Visible;
            list.Visibility = w == SomeProfiles ? Visibility.Visible : Visibility.Collapsed;
            timing.Visibility = w == ActiveSelection || f == "At sign-in" ? Visibility.Collapsed : Visibility.Visible;
            whatHint.Text = w == ActiveSelection ? "Backs up " + Selected().Length + " selected sources to " + (dest ?? "no destination") + ". Savepunkt must stay open, and changing the selection stops the schedule."
                : "Each profile uses its own sources and destinations. Unchanged profiles are skipped." + (w == EveryProfile ? " New profiles are included." : "");
        };
        frequency.SelectionChanged += (s, e) => refresh(); what.SelectionChanged += (s, e) => refresh(); refresh();
        Act(a, "Cancel", d.Close);
        Act(a, "Save schedule", () =>
        {
            var next = Json().Deserialize<Options>(Json().Serialize(prefs));
            next.Frequency = frequency.SelectedItem as string ?? "Off"; next.Weekday = day.SelectedIndex; next.Time = hour.Text.Trim();
            next.ByProfile = (string)what.SelectedItem != ActiveSelection; next.AllProfiles = (string)what.SelectedItem == EveryProfile;
            next.Profiles = list.Children.OfType<CheckBox>().Where(x => x.IsChecked == true).Select(x => (string)x.Tag).ToList();
            next.Background = hidden.IsChecked == true; next.CatchUp = late.IsChecked == true;
            if (save(next)) d.DialogResult = true;
        }, true);
        return d;
    }
    static void CheckSchedule(Options next)
    {
        TimeSpan when;
        if (next.Frequency == "Off") return;
        if (next.Frequency != "At sign-in" && !TimeSpan.TryParseExact(next.Time, @"hh\:mm", null, out when)) throw new Exception("Use 24-hour time, for example 18:30.");
        if (!next.ByProfile)
        {
            if (Selected().Length == 0 || !Directory.Exists(dest)) throw new Exception("Select sources and an available destination first.");
            return;
        }
        var files = ScheduledFiles(next);
        if (files.Length == 0) throw new Exception(next.AllProfiles ? "Save a profile first." : "Select at least one profile.");
        foreach (var file in files)
        {
            var p = ReadProfile(file);
            if (string.IsNullOrEmpty(p.Target) || new Scope(p).Roots.Length == 0) throw new Exception("Add sources and a destination to " + p.Name + " first.");
        }
    }
    static bool SaveSchedule(Options next)
    {
        CheckSchedule(next);
        if (next.Frequency != "Off")
        {
            string what = next.ByProfile ? string.Join("\n", ScheduledFiles(next).Take(12).Select(x => { var p = ReadProfile(x); return p.Name + "   ·   " + p.Target; })) + (ScheduledFiles(next).Length > 12 ? "\nAnd " + (ScheduledFiles(next).Length - 12) + " more" : "") : Selected().Length + " selected sources to\n" + dest;
            if (MessageBox.Show("Allow unattended backups?\n\n" + ScheduleSummary(next) + "\n\n" + what, "Confirm schedule", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return false;
        }
        StoreSchedule(next, DateTime.Now, LoginOption, TaskName()); return true;
    }
    static void StoreSchedule(Options next, DateTime now, Action<bool> startup, string task)
    {
        var previous = prefs; string before = portable ? null : NeedsTask(previous) || NeedsTask(next) ? TaskDefinition(task) : null;
        // The first run is the next planned time, not one that already passed.
        if (next.ByProfile) { next.LastRun = now.ToString("s", System.Globalization.CultureInfo.InvariantCulture); next.LastResult = ""; }
        prefs = next;
        try
        {
            if (!next.ByProfile && next.Frequency != "Off") { prefs.Selection = SelectionId(prefs.Exclude, prefs.Smart); SaveProfile(activeName, "session.json"); }
            if (NeedsTask(next))
            {
                try { RegisterTask(task, TaskXml(next, ThisProgram(), now)); }
                catch (Exception ex) { throw new IOException("Windows did not accept the scheduled task. Turn off \"Run when Savepunkt is closed\" to use the schedule while the app is open.\n\n" + ex.Message); }
            }
            else if (before != null) DeleteTask(task);
            if (previous.StartWithWindows || next.StartWithWindows || previous.Frequency == "At sign-in" || next.Frequency == "At sign-in") startup(next.StartWithWindows || next.Frequency == "At sign-in");
            SaveOptions();
        }
        catch
        {
            prefs = previous;
            try { if (before != null) RegisterTask(task, before); else if (NeedsTask(next)) DeleteTask(task); } catch { }
            throw;
        }
        scheduleStatus = "";
    }
}
