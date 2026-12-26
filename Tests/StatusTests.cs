using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

partial class Savepunkt
{
    static void StatusTests()
    {
        var previous = store; var prior = prefs;
        var root = Path.GetFullPath(@"work\status-" + Guid.NewGuid().ToString("N").Substring(0, 6));
        try
        {
            prefs = new Options();
            store = Directory.CreateDirectory(Path.Combine(root, "data")).FullName;
            QuickStatusTests(root); RememberedDriveTests(root); DashboardTests();
        }
        finally { store = previous; prefs = prior; }
    }
    static void QuickStatusTests(string root)
    {
        var source = Directory.CreateDirectory(Path.Combine(root, "src")).FullName;
        var primary = Directory.CreateDirectory(Path.Combine(root, "primary")).FullName;
        var second = Directory.CreateDirectory(Path.Combine(root, "second")).FullName;
        var slot = Path.Combine(source, "slot.sav"); File.WriteAllText(slot, "12345678");
        var p = new Profile { Name = "Status", Target = primary, Paths = new[] { source }, Rules = new Dictionary<string, bool> { { source, true } }, Filters = new Dictionary<string, string[]>(), Labels = new Dictionary<string, string>() };
        StoreProfile(p); string file = Saved().Single(); p = ReadProfile(file);
        Func<ProfileStatus> check = () => QuickStatus(file, p);
        var chosen = p.Rules; Require(EmptyProfileWarning(p) == null, "Selected profile saves without a warning");
        p.Rules = new Dictionary<string, bool>(); var none = check();
        Require(NothingSelected(p) && EmptyProfileWarning(p).Contains("Status will not back up") && none.State != Shield.Protected && none.Message == "Nothing is selected in this profile" && none.Fix == Fix.Profiles, "Warn about a profile with nothing selected");
        p.Rules = new Dictionary<string, bool> { { slot, true } }; Require(!NothingSelected(p), "A single selected file counts as a selection");
        p.Rules = chosen;
        Func<Action<BackupResult>, bool> edit = change => SaveResult(file, primary, change);

        var now = check();
        Require(now.State == Shield.None && now.Fix == Fix.BackUp && now.Last == null, "No backup is not protected");
        ProfileBackup(file, p, new Scope(p).Scan(), new Job());
        now = check();
        Require(now.State == Shield.Protected && now.Drives == 1 && now.Last != null, "Fresh backup is protected");
        ForgetResults(file);
        Require(check().State == Shield.Protected && !File.Exists(Path.Combine(store, ResultsName(file))), "Recognize backups from earlier versions without writing");
        var time = File.GetLastWriteTimeUtc(slot); File.SetLastWriteTimeUtc(slot, time.AddMinutes(1));
        Require(check().State == Shield.Attention, "Earlier backup with changed source");
        File.SetLastWriteTimeUtc(slot, time);

        ProfileBackup(file, p, new Scope(p).Scan(), new Job());
        File.WriteAllText(slot, "123456789"); now = check();
        Require(now.State == Shield.Attention && now.Fix == Fix.BackUp && now.Message.StartsWith("Changed"), "Changed source needs attention");
        File.WriteAllText(slot, "1");
        try { ProfileBackup(file, p, new Scope(p).Scan(), new Job(), "", true); } catch (IOException) { }
        Require(check().Message.Contains("shrank"), "Paused backup explains why");
        File.Move(slot, slot + ".away"); Directory.Move(source, source + "-away"); now = check();
        Require(now.State == Shield.Attention && now.Message.Contains("missing"), "Missing source needs attention");
        Directory.Move(source + "-away", source); File.Move(slot + ".away", slot);

        var policy = new Policy { Extra = new List<string> { second } };
        WriteLocal(PolicyPath(file), Json().Serialize(policy));
        Require(check().Fix == Fix.Protection, "Unconfirmed destination asks for review");
        policy.Selection = RuleId(p); WriteLocal(PolicyPath(file), Json().Serialize(policy));
        ProfileBackup(file, p, new Scope(p).Scan(), new Job()); now = check();
        Require(now.State == Shield.Protected && now.Drives == 1, "Two folders on one drive count once");
        Directory.Move(second, second + "-away"); now = check();
        Require(now.State == Shield.Attention && now.Message.Contains("folder is missing"), "Missing destination folder");
        Directory.Move(second + "-away", second);

        var pairs = new[] { new KeyValuePair<string, Profile>(file, p) };
        Require(VerifyProfiles(pairs, new Job())[0].StartsWith("2 copies verified   ·   0 damaged") && check().State == Shield.Protected, "Verify every copy");
        var copy = Directory.GetFiles(Path.Combine(primary, ResultsFor(file).Destinations.Single(x => x.Path == primary).Folder), "slot.sav", SearchOption.AllDirectories).Single();
        var stamp = File.GetLastWriteTimeUtc(copy); File.WriteAllText(copy, "2"); File.SetLastWriteTimeUtc(copy, stamp);
        Require(VerifyProfiles(pairs, new Job())[0].StartsWith("1 copy verified   ·   1 damaged") && check().State == Shield.Attention && check().Message.Contains("damaged"), "Damaged copy is no longer protected");
        ProfileBackup(file, p, new Scope(p).Scan(), new Job());
        Require(check().State == Shield.Protected, "New backup clears the damage");
        Directory.Delete(Backups(primary).Single(x => Path.GetFileName(x) == ResultsFor(file).Destinations.Single(y => y.Path == primary).Folder), true);
        Require(check().State == Shield.Attention, "Never fall back to a damaged copy");

        bool stopped = false;
        try { QuickStatus(file, p, new CancellationToken(true)); } catch (OperationCanceledException) { stopped = true; }
        Require(stopped, "Cancel the quick check");
        p.Target = null; Require(QuickStatus(file, p).State == Shield.None, "Profile without destination");
    }
    static void RememberedDriveTests(string root)
    {
        var source = Directory.CreateDirectory(Path.Combine(root, "usbsrc")).FullName; File.WriteAllText(Path.Combine(source, "a.sav"), "data");
        var p = new Profile { Name = "USB", Target = @"Q:\Saves", Paths = new[] { source }, Rules = new Dictionary<string, bool> { { source, true } }, Filters = new Dictionary<string, string[]>(), Labels = new Dictionary<string, string>() };
        var scope = new Scope(p); var plan = scope.Scan();
        var results = new ProfileResults();
        results.Destinations.Add(new BackupResult { Path = @"Q:\Saves", Volume = "volume:USB", Label = "Backup USB", Attempt = DateTime.UtcNow.ToString("o"), Success = DateTime.UtcNow.ToString("o"), Folder = "Savepunkt-x", Fingerprint = "same" });
        Func<string, Volume[], TargetCheck> check = (print, drives) => CheckTarget("profil-usb.json", p.Target, results, print, scope, plan, drives.ToList(), CancellationToken.None);
        var none = new Volume[0]; var other = new Volume { Root = @"Q:\", Id = "volume:OTHER" }; var moved = new Volume { Root = @"R:\", Id = "volume:USB" };
        Require(check("same", none).Current && !check("same", none).Connected, "Unplugged drive with an up-to-date copy stays protected");
        Require(!check("new", none).Current && check("new", none).Fix == Fix.Check && check("new", none).Message.Contains("Backup USB"), "Ask for the drive when files changed");
        Require(!check("new", new[] { other }).Connected && check("new", new[] { other }).Message.Contains("different drive"), "Another drive on the same letter is refused");
        Require(check("new", new[] { other, moved }).Fix == Fix.Relocate && check("new", new[] { moved }).Message.Contains("is now R:"), "Point out a new drive letter");
    }
    static IEnumerable<T> Within<T>(DependencyObject parent) where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            if (child is T) yield return (T)child;
            foreach (var inner in Within<T>(child)) yield return inner;
        }
    }
    static void DashboardTests()
    {
        var day = new DateTime(2026, 3, 2, 9, 0, 0);
        Require(Ago(day, day) == "today 09:00" && Ago(day.AddHours(-10), day) == "yesterday 23:00" && Ago(day.AddDays(-6), day) == "6 days ago", "Backup age");
        Func<Shield, Fix, ProfileStatus> item = (state, fix) => new ProfileStatus { File = "profil-x.json", Profile = new Profile { Name = state + " " + fix }, State = state, Fix = fix, Message = "Message", Drives = 1 };
        var good = item(Shield.Protected, Fix.Nothing); var bad = item(Shield.Attention, Fix.BackUp);
        Require(Headline(new[] { good }) == "Your profile is protected" && Headline(new[] { good, good }) == "All 2 profiles are protected" && Headline(new[] { good, bad }) == "1 of 2 profiles are protected" && Headline(new ProfileStatus[0]).StartsWith("No profiles"), "Dashboard headline");
        var host = new StackPanel(); ShowStatus(null, host, new List<ProfileStatus> { good, bad, item(Shield.None, Fix.Profiles) }, () => { });
        Require(Within<Button>(host).Where(x => !(x.ToolTip is ToolTip)).Select(x => (string)x.Content).SequenceEqual(new[] { "Verify all files", "Edit profile", "Back up now" }), "One action per warning");
        var d = BuildDashboard(); d.ShowActivated = false; d.Show();
        UntilDesktop(() => Within<TextBlock>(d).Any(x => x.Text.StartsWith("Your profile")));
        var labels = Within<Button>(d).Select(x => x.Content as string).ToArray();
        Require(new[] { "Preview selection", "Open backup", "Storage management", "Installed games", "Backup options", "Close" }.All(labels.Contains), "Existing dashboard tools remain");
        d.Close();
    }
}
