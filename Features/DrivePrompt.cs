using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using F = System.Windows.Forms;

partial class Savepunkt
{
    // Volume identity, and whether only copies that already waited count.
    static readonly Dictionary<string, bool> arrivals = new Dictionary<string, bool>(CI);
    static readonly HashSet<string> announced = new HashSet<string>(CI);
    static bool checkingDrives, driveRunning, closeAfterDrive;

    // Closing during an automatic drive backup waits for it to finish.
    static void CloseAfterDrive()
    {
        if (!driveRunning || (prefs.CloseToTray && !exiting)) return;
        closeAfterDrive = true; Say("Savepunkt closes when the drive backup is finished.");
    }

    static void WatchDrives()
    {
        var source = System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle());
        source.AddHook((IntPtr handle, int message, IntPtr kind, IntPtr data, ref bool handled) =>
        {
            // WM_DEVICECHANGE, DBT_DEVICEARRIVAL, DBT_DEVTYP_VOLUME
            if (message == 0x219 && kind.ToInt64() == 0x8000 && data != IntPtr.Zero && System.Runtime.InteropServices.Marshal.ReadInt32(data, 4) == 2)
                DriveArrived(System.Runtime.InteropServices.Marshal.ReadInt32(data, 12));
            return IntPtr.Zero;
        });
        w.Activated += (s, e) => w.Dispatcher.BeginInvoke(new Action(CheckDrives));
        foreach (var drive in Volumes()) arrivals[drive.Id] = true;
    }
    static async void DriveArrived(int letters)
    {
        // Give Windows a moment to make the file system ready.
        for (int attempt = 0; attempt < 5; attempt++)
        {
            await Task.Delay(1500);
            var found = Volumes().Where(x => (letters & (1 << (x.Root[0] - 'A'))) != 0).ToArray();
            if (found.Length == 0) continue;
            foreach (var drive in found) { arrivals[drive.Id] = false; announced.Remove(drive.Id); }
            CheckDrives(); return;
        }
    }
    static async void CheckDrives()
    {
        if (checkingDrives || arrivals.Count == 0 || background || !CanWatch()) return;
        checkingDrives = true;
        try
        {
            foreach (var arrival in arrivals.ToArray())
            {
                var volumes = Volumes(); var matches = volumes.Where(x => CI.Equals(x.Id, arrival.Key)).ToArray();
                // Cloned drives cannot be told apart. Dashboard still shows their status.
                if (matches.Length != 1) { arrivals.Remove(arrival.Key); continue; }
                var drive = matches[0]; var rule = RuleFor(drive.Id);
                if (!rule.Automatic && !rule.Ask) { arrivals.Remove(arrival.Key); continue; }
                var jobs = await Task.Run(() => PendingOn(drive, volumes, arrival.Value));
                if (!CanWatch()) return;
                if (jobs.Count == 0) { arrivals.Remove(arrival.Key); continue; }
                if (rule.Automatic && !portable) { arrivals.Remove(arrival.Key); await RunDriveAutomatically(drive, jobs); continue; }
                if (!w.IsVisible || w.WindowState == WindowState.Minimized)
                {
                    // Keep it queued. The question appears when the window opens.
                    if (announced.Add(drive.Id)) AnnounceDrive(drive, jobs.Count);
                    continue;
                }
                arrivals.Remove(arrival.Key);
                var prompt = DriveWindow(drive, jobs); prompt.ShowActivated = w.IsActive; prompt.ShowDialog();
            }
        }
        catch (Exception ex) { Say("Could not check the connected drive. " + ex.Message); }
        finally { checkingDrives = false; }
    }
    static string Waiting(int count) { return count == 1 ? "1 profile is waiting" : count + " profiles are waiting"; }
    static void AnnounceDrive(Volume drive, int count)
    {
        if (tray == null) return;
        bool shown = tray.Visible; tray.Visible = true;
        tray.ShowBalloonTip(6000, DriveTitle(drive) + " is connected", Waiting(count) + ". Click to review.", F.ToolTipIcon.Info);
        if (shown) return;
        // A minimized window normally has no tray icon.
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
        timer.Tick += (s, e) => { timer.Stop(); if (!exiting && w.IsVisible) tray.Visible = false; }; timer.Start();
    }
    static async Task RunDriveAutomatically(Volume drive, List<DriveJob> jobs)
    {
        var panel = Get<Grid>("Main"); occupied = driveRunning = true; panel.IsEnabled = false;
        List<string> lines;
        try
        {
            Say("Backing up to " + DriveTitle(drive) + "…");
            lines = await Task.Run(() => RunDriveJobs(jobs, drive, new Job()));
        }
        catch (Exception ex) { lines = new List<string> { DriveTitle(drive) + "   ·   " + ex.Message, "" }; }
        finally { panel.IsEnabled = true; occupied = driveRunning = false; }
        if (closeAfterDrive) { closeAfterDrive = false; w.Close(); return; }
        Say(lines[0]);
        string text = string.Join("\n", lines.Where(x => x != ""));
        if (tray != null && tray.Visible) tray.ShowBalloonTip(6000, "Savepunkt", text.Length > 250 ? text.Substring(0, 250) + "…" : text, lines.Count > 1 ? F.ToolTipIcon.Warning : F.ToolTipIcon.Info);
    }
    static Window DriveWindow(Volume drive, List<DriveJob> jobs)
    {
        StackPanel b, a; var d = Sheet("Backup drive connected", out b, out a); d.Width = 560; d.Height = 470;
        Note(b, DriveTitle(drive) + " is connected", true); Note(b, drive.Root.Substring(0, 2) + "   ·   " + Space(drive.Root));
        var card = Card(b); Note(card, Waiting(jobs.Count)).FontWeight = FontWeights.SemiBold;
        foreach (var item in jobs.Take(8)) Note(card, item.Profile.Name + "   ·   " + item.Path);
        if (jobs.Count > 8) Note(card, "And " + (jobs.Count - 8) + " more");
        if (jobs.Any(x => x.Moved)) Note(b, "This drive has a new letter. Continuing updates the destination in these profiles to " + drive.Root.Substring(0, 2) + ".");
        CheckBox always = null;
        if (portable) Note(b, "Automatic backups to a drive are unavailable in portable mode.");
        else always = Field(b, "Always back up to this drive automatically", false);
        Note(b, "Only copies on this drive are updated. Close games and apps first. Change this later in Dashboard → Backup drives.");
        Act(a, "Not now", d.Close);
        Act(a, "Back up now", () =>
        {
            if (always != null && always.IsChecked == true) SaveDriveRule(drive, true, true);
            d.Close();
            RunTool(w.IsVisible ? w : null, "Back up to " + DriveTitle(drive), j => RunDriveJobs(jobs, drive, j));
        }, true);
        return d;
    }
    static List<BackupResult> RememberedDrives()
    {
        return Saved().SelectMany(x => ResultsFor(x).Destinations).Where(x => !string.IsNullOrEmpty(x.Volume) && x.Success != null)
            .GroupBy(x => x.Volume, CI).Select(g => g.OrderByDescending(x => x.Success, StringComparer.Ordinal).First()).OrderBy(x => DriveName(x), CI).ToList();
    }
    static Window DrivesWindow()
    {
        StackPanel b, a; var d = Sheet("Backup drives", out b, out a);
        Title(b, "When a drive is connected", "A drive appears here after a saved profile has been backed up to it. Savepunkt must be running, for example in the tray. Nothing happens if the copies are up to date.");
        Note(b, "Choose what happens when a drive with your backups is connected while Savepunkt is running.");
        var volumes = Volumes(); var drives = RememberedDrives();
        if (drives.Count == 0) Note(b, "No drives yet. Back up a saved profile first.");
        foreach (var entry in drives)
        {
            var here = volumes.FirstOrDefault(x => CI.Equals(x.Id, entry.Volume)); var rule = RuleFor(entry.Volume); var last = ResultTime(entry.Success);
            var drive = here ?? new Volume { Id = entry.Volume, Label = entry.Label, Root = entry.Path.Substring(0, 3) };
            var card = Card(b); Note(card, DriveTitle(drive), true);
            Note(card, (here == null ? "Not connected" : "Connected as " + here.Root.Substring(0, 2)) + (last == null ? "" : "   ·   Last backup " + Ago(last.Value, DateTime.Now)));
            var ask = Field(card, "Ask when copies are waiting", rule.Ask); var automatic = Field(card, "Back up automatically without asking", rule.Automatic && !portable);
            automatic.IsEnabled = !portable; ask.IsEnabled = automatic.IsChecked != true;
            RoutedEventHandler save = (s, e) =>
            {
                try { SaveDriveRule(drive, automatic.IsChecked == true, ask.IsChecked == true); }
                catch (Exception ex) { MessageBox.Show(d, ex.Message, "Savepunkt"); var kept = RuleFor(entry.Volume); automatic.IsChecked = kept.Automatic; ask.IsChecked = kept.Ask; }
                ask.IsEnabled = automatic.IsChecked != true;
            };
            ask.Click += save; automatic.Click += save;
        }
        Note(b, portable ? "Automatic backups are unavailable in portable mode." : "Changes are saved immediately. Automatic backups still pause when files are missing or much smaller.");
        Act(a, "Close", d.Close); return d;
    }
}
