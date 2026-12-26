using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

partial class Savepunkt
{
    static void ProfileScheduleTests()
    {
        var previous = store; var prior = prefs; var status = scheduleStatus;
        var root = Path.GetFullPath(@"work\plan-" + Guid.NewGuid().ToString("N").Substring(0, 6));
        try
        {
            store = Directory.CreateDirectory(Path.Combine(root, "data")).FullName;
            DueTests(); UpgradeTests(); RunTests(root); EditorTests(root); TaskTests();
        }
        finally { store = previous; prefs = prior; scheduleStatus = status; background = false; }
    }
    static void DueTests()
    {
        var monday = new DateTime(2026, 1, 5, 18, 0, 0);
        var o = new Options { ByProfile = true, Frequency = "Daily", Time = "18:00", LastRun = monday.AddDays(-1).ToString("s") };
        Require(!ProfilesDue(o, monday.AddSeconds(-1), false) && ProfilesDue(o, monday, false) && NextRun(o, monday.AddHours(-1)) == monday, "Daily profile schedule");
        Require(ProfilesDue(o, monday.AddHours(15), false), "Catch up the next morning");
        o.CatchUp = false; Require(!ProfilesDue(o, monday.AddHours(1), false) && ProfilesDue(o, monday.AddMinutes(5), false), "Skip a missed time");
        o.CatchUp = true; o.LastRun = monday.ToString("s"); Require(!ProfilesDue(o, monday.AddHours(3), false) && ProfilesDue(o, monday.AddDays(1), false), "Run once per planned time");
        o.Frequency = "Weekly"; o.Weekday = 1; o.LastRun = monday.AddDays(-7).ToString("s");
        Require(ProfilesDue(o, monday.AddDays(2), false) && !ProfilesDue(o, monday.AddDays(-1), false) && NextRun(o, monday.AddDays(2)) == monday.AddDays(7), "Weekly catch-up on another day");
        o.Frequency = "At sign-in"; Require(ProfilesDue(o, monday, true) && !ProfilesDue(o, monday, false), "Profile schedule at sign-in");
        o.ByProfile = false; o.Frequency = "Daily"; Require(!ProfilesDue(o, monday.AddDays(9), false), "Earlier schedules keep the old path");
    }
    static void UpgradeTests()
    {
        File.WriteAllText(ConfigFile, "{\"Frequency\":\"Daily\",\"Time\":\"18:00\",\"Selection\":\"abc\",\"Last\":\"20260101\",\"Smart\":true}");
        ReadOptions();
        Require(!prefs.ByProfile && prefs.Frequency == "Daily" && prefs.Selection == "abc" && prefs.CatchUp && !NeedsTask(prefs) && ScheduleSummary(prefs) == "Daily at 18:00", "Schedule from 1.4.2 is unchanged");
    }
    static string PlanProfile(string root, string name, string target)
    {
        var source = Directory.CreateDirectory(Path.Combine(root, name)).FullName; File.WriteAllText(Path.Combine(source, "slot.sav"), name + " data");
        var before = Saved();
        StoreProfile(new Profile { Name = name, Target = target, Paths = new[] { source }, Rules = new Dictionary<string, bool> { { source, true } }, Filters = new Dictionary<string, string[]>(), Labels = new Dictionary<string, string>() });
        return Saved().Except(before).Single();
    }
    static void WaitForRun() { UntilDesktop(() => !occupied); }
    static void RunTests(string root)
    {
        var target = Directory.CreateDirectory(Path.Combine(root, "out")).FullName;
        string one = PlanProfile(root, "One", target), two = PlanProfile(root, "Two", target);
        prefs = new Options { ByProfile = true, Frequency = "Daily", Time = DateTime.Now.ToString("HH:mm"), LastRun = DateTime.Now.AddDays(-1).ToString("s") }; SaveOptions();
        Scheduled(); Require(occupied, "Profile schedule starts"); WaitForRun();
        Require(Backups(target).Length == 2 && scheduleStatus.Contains("2 backed up") && QuickStatus(one, ReadProfile(one)).State == Shield.Protected, "Back up every scheduled profile");
        ReadOptions(); Require(LastRun(prefs) > DateTime.Now.AddMinutes(-2) && prefs.LastResult == scheduleStatus, "Remember the run");
        Scheduled(); Require(!occupied && Backups(target).Length == 2, "No second run for the same time");
        scheduleRequested = true; Scheduled(); Require(!occupied && !scheduleRequested, "Windows and the open app do not run twice");

        Action again = () => { prefs.LastRun = DateTime.Now.AddDays(-1).ToString("s"); Scheduled(); WaitForRun(); };
        File.WriteAllText(Path.Combine(root, "One", "slot.sav"), "One data changed"); again();
        Require(Backups(target).Length == 3 && scheduleStatus.Contains("1 backed up") && scheduleStatus.Contains("1 unchanged"), "Skip unchanged profiles");
        File.WriteAllText(Path.Combine(root, "Two", "slot.sav"), "T"); File.WriteAllText(Path.Combine(root, "One", "slot.sav"), "One data changed again"); again();
        Require(Backups(target).Length == 4 && scheduleStatus.Contains("1 backed up") && scheduleStatus.Contains("Two: File shrank"), "One problem does not stop the others");
        prefs.AllProfiles = false; prefs.Profiles = new List<string> { Path.GetFileName(one), "profil-deleted.json" };
        Require(ScheduledFiles(prefs).Single() == one, "Selected profiles only");
        prefs.Profiles.Clear(); again(); Require(prefs.LastResult.Contains("No scheduled profiles"), "Report an empty schedule");

        File.WriteAllText(Path.Combine(root, "One", "slot.sav"), "One data on another drive");
        SaveResult(one, target, x => { }); var results = ResultsFor(one); results.Destinations.ForEach(x => x.Volume = "volume:OTHER"); WriteLocal(ResultsName(one), Json().Serialize(results));
        int count = Backups(target).Length; bool refused = false; var p = ReadProfile(one);
        try { ProfileBackup(one, p, new Scope(p).Scan(), new Job(), "", true, true); } catch (IOException ex) { refused = ex.Message.Contains("different drive"); }
        Require(refused && Backups(target).Length == count, "Unattended backup refuses an unknown drive");
        ProfileBackup(one, p, new Scope(p).Scan(), new Job()); Require(FamiliarDrive(one, target), "Manual backup accepts the new drive");
    }
    static void EditorTests(string root)
    {
        prefs = new Options { CloseToTray = true, Keep = 7, Exclude = "*.tmp" }; Options saved = null;
        var d = ScheduleWindow(x => { saved = x; return false; });
        var choices = Within<ComboBox>(d).ToArray(); var save = Within<Button>(d).Single(x => (string)x.Content == "Save schedule");
        choices[0].SelectedItem = "Weekly"; choices[1].SelectedItem = "Friday"; choices[2].SelectedItem = SomeProfiles;
        Within<TextBox>(d).Single().Text = "07:30";
        var boxes = Within<CheckBox>(d).ToArray(); boxes.First(x => (string)x.Content == "One").IsChecked = true;
        save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, save));
        Require(saved.Frequency == "Weekly" && saved.Weekday == 5 && saved.Time == "07:30" && saved.ByProfile && !saved.AllProfiles && saved.Profiles.Count == 1 && saved.Background && saved.CatchUp && saved.CloseToTray && saved.Keep == 7 && saved.Exclude == "*.tmp", "Schedule editor keeps other settings");
        CheckSchedule(saved); saved.Time = "25:00"; bool rejected = false; try { CheckSchedule(saved); } catch (Exception) { rejected = true; }
        saved.Time = "07:30"; saved.Profiles.Clear(); try { CheckSchedule(saved); rejected = false; } catch (Exception) { }
        Require(rejected, "Reject invalid schedules");
        prefs = new Options { Frequency = "Daily", Time = "18:00" };
        Require((string)Within<ComboBox>(ScheduleWindow(x => false)).ElementAt(2).SelectedItem == ActiveSelection, "Earlier schedule opens unchanged");
        bool wasPortable = portable;
        try { portable = true; Require(!Within<CheckBox>(ScheduleWindow(x => false)).First(x => (string)x.Content == "Run when Savepunkt is closed").IsEnabled && !NeedsTask(new Options { ByProfile = true, Frequency = "Daily" }), "No Windows task in portable mode"); }
        finally { portable = wasPortable; }
    }
    static void TaskTests()
    {
        // A uniquely named task that is due tomorrow and removed again.
        string name = "Savepunkt test " + Guid.NewGuid().ToString("N"); var now = DateTime.Now; var starts = new List<bool>();
        var plan = new Options { ByProfile = true, Frequency = "Daily", Time = now.AddMinutes(-5).ToString("HH:mm") };
        try
        {
            prefs = new Options();
            StoreSchedule(plan, now, starts.Add, name);
            Require(CI.Equals(TaskProgram(name), ThisProgram()) && TaskDefinition(name).Contains(RunArgument) && starts.Count == 0 && !ProfilesDue(prefs, now, false), "Create the Windows task without running at once");
            string old = @"C:\Old & gone\Savepunkt.exe", fresh = @"C:\New place æ\Savepunkt.exe";
            Require(!MoveTask(name, old, fresh) && MoveTask(name, ThisProgram(), old) && MoveTask(name, old, fresh) && TaskProgram(name) == fresh, "Move the task only for the same program");
            Require(!RemoveTask(name, old) && TaskProgram(name) != null, "Uninstall leaves other copies alone");
            var weekly = Json().Deserialize<Options>(Json().Serialize(plan)); weekly.Frequency = "Weekly"; weekly.Weekday = 0; weekly.CatchUp = false;
            StoreSchedule(weekly, now, starts.Add, name);
            Require(TaskDefinition(name).Contains("<Sunday") && !TaskDefinition(name).Contains("<StartWhenAvailable>true") && CI.Equals(TaskProgram(name), ThisProgram()), "Replace the task");
            var broken = Json().Deserialize<Options>(Json().Serialize(plan)); broken.Frequency = "At sign-in"; bool failed = false;
            try { StoreSchedule(broken, now, x => { throw new IOException("blocked"); }, name); } catch (IOException) { failed = true; }
            Require(failed && prefs.Frequency == "Weekly" && TaskDefinition(name).Contains("<Sunday"), "Restore the task when saving fails");
            StoreSchedule(new Options { ByProfile = true }, now, starts.Add, name);
            Require(TaskDefinition(name) == null, "Remove the task with the schedule");
        }
        finally { DeleteTask(name); }
    }
}
