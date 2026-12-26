using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Savepunkt
{
    // Real drive letters made with subst, with their own simulated volume identity.
    sealed class FakeUsb : IDisposable
    {
        public readonly Volume Drive; readonly string folder; char letter;
        public FakeUsb(string folder, string id, string label) { this.folder = Directory.CreateDirectory(folder).FullName; Drive = new Volume { Id = id, Label = label }; }
        public void Plug(char at)
        {
            Unplug(); Subst(at + ": \"" + folder + "\""); letter = at; Drive.Root = at + @":\"; fakeVolumes[at] = Drive;
        }
        public void Unplug() { if (letter == 0) return; Subst(letter + ": /D"); fakeVolumes.Remove(letter); letter = (char)0; }
        static void Subst(string args)
        {
            using (var run = Process.Start(new ProcessStartInfo("subst.exe", args) { UseShellExecute = false, CreateNoWindow = true })) { run.WaitForExit(); if (run.ExitCode != 0) throw new IOException("subst " + args); }
        }
        public void Dispose() { Unplug(); }
    }
    static void DriveTests()
    {
        var previous = store; var prior = prefs; var oldRules = rulesByProfile;
        var root = Path.GetFullPath(@"work\drives-" + Guid.NewGuid().ToString("N").Substring(0, 6));
        var free = Enumerable.Range('H', 19).Select(x => (char)x).Where(x => !Directory.Exists(x + @":\") && !DriveInfo.GetDrives().Any(y => y.Name[0] == x)).Take(2).ToArray();
        char q = free[0], r = free[1];
        fakeVolumes = new Dictionary<char, Volume>();
        try
        {
            store = Directory.CreateDirectory(Path.Combine(root, "data")).FullName; prefs = new Options { AllProfiles = true };
            using (var usb = new FakeUsb(Path.Combine(root, "usb"), "volume:USB-1", "Backup USB"))
            using (var other = new FakeUsb(Path.Combine(root, "other"), "volume:USB-2", "Other"))
            {
                Directory.CreateDirectory(Path.Combine(root, "usb", "Saves")); Directory.CreateDirectory(Path.Combine(root, "other", "Saves"));
                DriveFlow(root, usb, other, q, r);
            }
        }
        finally { fakeVolumes = null; store = previous; prefs = prior; rulesByProfile = oldRules; arrivals.Clear(); }
    }
    static void DriveFlow(string root, FakeUsb usb, FakeUsb other, char q, char r)
    {
        var home = Directory.CreateDirectory(Path.Combine(root, "home")).FullName; string away = q + @":\Saves", moved = r + @":\Saves", slot = Path.Combine(root, "Game", "slot.sav");
        usb.Plug(q);
        string file = PlanProfile(root, "Game", home); var p = ReadProfile(file);
        WriteLocal(PolicyPath(file), Json().Serialize(new Policy { Selection = RuleId(p), Extra = new List<string> { away } }));
        Func<bool, int> pending = waiting => PendingOn(usb.Drive, Volumes(), waiting).Count;
        Require(pending(false) == 1 && pending(true) == 0, "Offer a new drive only when it is connected");
        ProfileBackup(file, p, new Scope(p).Scan(), new Job());
        Require(pending(false) == 0 && QuickStatus(file, p).Drives == 2, "Up-to-date drive is not offered");

        usb.Unplug(); File.WriteAllText(slot, "changed while the drive was away"); string message;
        Require(RunScheduled(file, out message) == RunState.Copied && Backups(home).Length == 2, "Schedule copies to the connected drive only");
        Require(ResultsFor(file).Destinations.Single(x => x.Path == away).Waiting && RunScheduled(file, out message) == RunState.Waiting && Backups(home).Length == 2, "Remember the copy that waits");
        usb.Plug(q);
        Require(pending(true) == 1, "Offer waiting copies");
        var lines = RunDriveJobs(PendingOn(usb.Drive, Volumes(), true), usb.Drive, new Job());
        Require(lines.Count == 1 && lines[0].Contains("1 backed up") && Backups(home).Length == 2 && Backups(away).Length == 2 && pending(false) == 0 && !ResultsFor(file).Destinations.Any(x => x.Waiting) && QuickStatus(file, p).State == Shield.Protected, "Copy only to the connected drive");

        usb.Unplug(); File.WriteAllText(slot, "changed before another drive arrived"); other.Plug(q);
        Require(PendingOn(other.Drive, Volumes(), false).Count == 0, "Never offer another drive on the same letter");
        for (int i = 0; i < 2; i++) { bool refused = false; try { ProfileBackup(file, p, new Scope(p).Scan(), new Job(), "", true); } catch (IOException ex) { refused = ex.Message.Contains("different drive"); } Require(refused && Backups(away).Length == 0, "Automatic backup refuses it, attempt " + (i + 1)); }
        other.Unplug();

        rulesByProfile = new Dictionary<string, ExitRule>(CI) { { Path.GetFileName(file), new ExitRule { Program = @"C:\game.exe", Selection = RuleId(p) } } };
        usb.Plug(r);
        var status = QuickStatus(file, p);
        Require(status.Fix == Fix.Relocate && status.Checks.Single(x => x.Moved != null).Moved == moved, "Dashboard suggests the new letter");
        var jobs = PendingOn(usb.Drive, Volumes(), false);
        Require(jobs.Single().Moved && jobs[0].Path == moved, "Find the drive on its new letter");
        lines = RunDriveJobs(jobs, usb.Drive, new Job()); p = ReadProfile(file);
        Require(lines.Count == 1 && OptionsFor(file).Extra.Single() == moved && OptionsFor(file).Selection == RuleId(p) && Backups(moved).Length == 3 && QuickStatus(file, p).State == Shield.Protected && ResultsFor(file).Destinations.Count(x => x.Volume == usb.Drive.Id) == 1, "Follow the new letter and stay confirmed");
        usb.Plug(q); string main = PlanProfile(root, "Main", away); var m = ReadProfile(main); ProfileBackup(main, m, new Scope(m).Scan(), new Job());
        rulesByProfile[Path.GetFileName(main)] = new ExitRule { Program = @"C:\main.exe", Selection = RuleId(m) };
        usb.Plug(r); m = MoveDestination(main, away, moved);
        Require(m.Target == moved && rulesByProfile[Path.GetFileName(main)].Selection == RuleId(m) && QuickStatus(main, m).State == Shield.Protected, "Move the main destination with its exit rule");

        File.WriteAllText(slot, "x");
        lines = RunDriveJobs(PendingOn(usb.Drive, Volumes(), false), usb.Drive, new Job());
        Require(lines.Count == 2 && lines[1].Contains("shrank"), "Safety pause applies to the drive");
        File.WriteAllText(slot, "a complete save once again, and longer than before");
        var clone = new Volume { Id = usb.Drive.Id, Root = q + @":\" };
        Require(PendingOn(new Volume { Id = usb.Drive.Id, Root = q + @":\" }, new List<Volume> { usb.Drive, clone }, false).Count == 0, "Cloned drives are not offered");

        DisconnectTest(root, usb, r, moved); ArrivalTests(file, slot, usb, r, moved); PromptTests(usb, file);
    }
    static void DisconnectTest(string root, FakeUsb usb, char letter, string target)
    {
        string file = PlanProfile(root, "Many", target); var p = ReadProfile(file);
        for (int i = 0; i < 400; i++) File.WriteAllText(Path.Combine(root, "Many", i + ".sav"), "file " + i);
        var job = new Job(); int before = Backups(target).Length; bool failed = false;
        var pull = Task.Run(() => { SpinWait.SpinUntil(() => job.Index > 25, 10000); usb.Unplug(); });
        try { ProfileBackup(file, p, new Scope(p).Scan(), job, "", true); } catch (IOException) { failed = true; }
        pull.Wait(); var entry = ResultsFor(file).Destinations.Single();
        Require(failed && entry.Success == null && entry.Waiting && QuickStatus(file, p).State != Shield.Protected, "Disconnecting during a copy leaves it waiting");
        usb.Plug(letter);
        Require(PendingOn(usb.Drive, Volumes(), true).Any(x => x.File == file) && RunDriveJobs(PendingOn(usb.Drive, Volumes(), true), usb.Drive, new Job()).Count == 1 && QuickStatus(file, p).State == Shield.Protected, "Finish the copy after reconnecting");
    }
    static void ArrivalTests(string file, string slot, FakeUsb usb, char letter, string target)
    {
        int mask = 1 << (letter - 'A'), count = Backups(target).Length; arrivals.Clear();
        SaveDriveRule(usb.Drive, false, false); DriveArrived(mask); UntilDesktop(() => arrivals.Count > 0 || announced.Count == 0 && !checkingDrives);
        var until = DateTime.UtcNow.AddSeconds(3); UntilDesktop(() => DateTime.UtcNow > until && !checkingDrives);
        Require(Backups(target).Length == count && arrivals.Count == 0, "Muted drive is left alone");
        SaveDriveRule(usb.Drive, true, true); ReadOptions(); Require(RuleFor(usb.Drive.Id).Automatic, "Remember automatic drives");
        bool wasPortable = portable;
        try { portable = true; arrivals[usb.Drive.Id] = false; CheckDrives(); UntilDesktop(() => !checkingDrives); Require(Backups(target).Length == count && arrivals.Count == 1, "Portable mode only asks"); }
        finally { portable = wasPortable; }
        arrivals.Clear(); DriveArrived(mask); UntilDesktop(() => Backups(target).Length > count && !occupied && !checkingDrives);
        Require(Backups(target).Length == count + 1 && QuickStatus(file, ReadProfile(file)).Stale.All(x => x != target), "Automatic backup when the drive arrives");
        var keep = prefs.CloseToTray;
        try
        {
            driveRunning = true; prefs.CloseToTray = true; CloseAfterDrive(); Require(!closeAfterDrive, "Close to tray does not queue closing");
            prefs.CloseToTray = false; CloseAfterDrive(); Require(closeAfterDrive, "Closing waits for the drive backup");
        }
        finally { driveRunning = closeAfterDrive = false; prefs.CloseToTray = keep; }
        arrivals[usb.Drive.Id] = false; CheckDrives(); UntilDesktop(() => !checkingDrives);
        Require(Backups(target).Length == count + 1 && arrivals.Count == 0, "Nothing to do for an up-to-date drive");
    }
    static void PromptTests(FakeUsb usb, string file)
    {
        var jobs = new List<DriveJob> { new DriveJob { File = file, Profile = ReadProfile(file), Configured = @"X:\Saves", Path = usb.Drive.Root + "Saves" } };
        var d = DriveWindow(usb.Drive, jobs); var text = string.Join("\n", Within<TextBlock>(d).Select(x => x.Text));
        Require(text.Contains("Backup USB is connected") && text.Contains("1 profile is waiting") && text.Contains("new letter") && Within<CheckBox>(d).Single().IsChecked == false && Within<Button>(d).Select(x => (string)x.Content).SequenceEqual(new[] { "Not now", "Back up now" }), "Drive prompt");
        var list = DrivesWindow(); var boxes = Within<CheckBox>(list).ToArray();
        var automatic = boxes.First(x => ((string)x.Content).StartsWith("Back up auto") && x.IsChecked == true);
        automatic.IsChecked = false; automatic.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent, automatic));
        Require(!RuleFor(usb.Drive.Id).Automatic && RuleFor(usb.Drive.Id).Ask, "Turn off automatic backup for a drive");
    }
    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wide, IntPtr data);
    static void DriveMessageTest()
    {
        // The same notification Windows sends when a drive gets a letter.
        var system = VolumeAt(Environment.SystemDirectory); var data = Marshal.AllocHGlobal(20);
        try
        {
            foreach (var part in new[] { 20, 2, 0, 1 << (system.Root[0] - 'A'), 0 }.Select((x, i) => new { x, i })) Marshal.WriteInt32(data, part.i * 4, part.x);
            UntilDesktop(() => !checkingDrives); occupied = true; arrivals.Clear();
            SendMessage(new System.Windows.Interop.WindowInteropHelper(w).Handle, 0x219, new IntPtr(0x8000), data);
            UntilDesktop(() => arrivals.ContainsKey(system.Id)); Require(!arrivals[system.Id], "Windows drive notification");
        }
        finally { occupied = false; arrivals.Clear(); Marshal.FreeHGlobal(data); }
    }
}
