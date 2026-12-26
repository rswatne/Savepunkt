using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

partial class Savepunkt
{
    static void FoundationTests()
    {
        var previous = store; var prior = prefs;
        var root = Path.GetFullPath(@"work\foundation-" + Guid.NewGuid().ToString("N").Substring(0, 6));
        try
        {
            prefs = new Options();
            store = Directory.CreateDirectory(Path.Combine(root, "data")).FullName;
            InstanceTests(root); VolumeTests(root); ResultTests(root);
        }
        finally { store = previous; prefs = prior; }
    }
    // Mutex ownership is per thread, so a second copy is played by another thread.
    static bool OtherCopy(string folder, int wait, out bool answered, bool schedule = false)
    {
        bool start = false, reply = false;
        var thread = new Thread(() => { using (var other = new SingleInstance(folder)) start = other.AcquireOrAsk(wait, schedule, out reply); });
        thread.Start(); thread.Join(); answered = reply; return start;
    }
    static void InstanceTests(string root)
    {
        bool answered; int shown = 0, ran = 0;
        var first = new SingleInstance(store);
        Require(first.AcquireOrAsk(0, false, out answered), "First copy starts");
        first.Listen(() => Interlocked.Increment(ref shown), () => Interlocked.Increment(ref ran));
        Require(!OtherCopy(store.ToUpperInvariant() + "\\", 5000, out answered) && answered && SpinWait.SpinUntil(() => shown > 0, 3000), "Second copy shows the first and stops");
        int before = shown;
        Require(!OtherCopy(store, 5000, out answered, true) && answered && SpinWait.SpinUntil(() => ran > 0, 3000) && shown == before, "Scheduled start hands over without showing the window");
        Require(OtherCopy(Path.Combine(root, "portable"), 0, out answered), "Separate settings folder can run alongside");
        first.StopListening();
        Require(!OtherCopy(store, 400, out answered) && !answered, "Unresponsive copy is reported");
        shown = 0; first.Listen(() => Interlocked.Increment(ref shown), () => Interlocked.Increment(ref ran));
        Require(SpinWait.SpinUntil(() => shown > 0, 3000), "Pending request is answered once listening");
        first.StopListening();
        var takeover = Task.Run(() => { bool reply; return OtherCopy(store, 10000, out reply); });
        Thread.Sleep(400); first.Dispose();
        Require(takeover.Wait(10000) && takeover.Result, "Updated copy waits for the old one to close");
    }
    static void VolumeTests(string root)
    {
        var here = VolumeAt(root);
        Require(here != null && here.Id == VolumeAt(here.Root).Id && here.Id.Length > 10 && LocateOn(root, here.Id, Volumes()) == root, "Identify the current drive");
        var free = Enumerable.Range('D', 23).Select(x => (char)x + @":\").First(x => !Directory.Exists(x));
        Require(VolumeAt(free) == null && VolumeAt(null) == null && VolumeAt(@"\\server\share") == null, "Missing drives have no identity");
        var usb = new Volume { Root = @"G:\", Id = "volume:NTFS-0000AAAA", Label = "Backup USB" };
        var clone = new Volume { Root = @"H:\", Id = usb.Id };
        var wrong = new Volume { Root = @"E:\", Id = "volume:NTFS-0000BBBB" };
        Require(LocateOn(@"E:\Saves", usb.Id, new[] { wrong, usb }) == @"G:\Saves", "Follow a drive to a new letter");
        Require(LocateOn(@"E:\Saves", usb.Id, new[] { wrong }) == null, "Reject another drive on the same letter");
        Require(LocateOn(@"E:\Saves", usb.Id, new[] { usb, clone }) == null && LocateOn(@"H:\Saves", usb.Id, new[] { usb, clone }) == @"H:\Saves", "Never guess between cloned drives");
    }
    static void ResultTests(string root)
    {
        var source = Directory.CreateDirectory(Path.Combine(root, "src")).FullName;
        var primary = Directory.CreateDirectory(Path.Combine(root, "primary")).FullName;
        var second = Directory.CreateDirectory(Path.Combine(root, "second")).FullName;
        var slot = Path.Combine(source, "slot.sav"); File.WriteAllText(slot, "12345678");
        var p = new Profile { Name = "Results", Target = primary, Paths = new[] { source }, Rules = new Dictionary<string, bool> { { source, true } }, Filters = new Dictionary<string, string[]>(), Labels = new Dictionary<string, string>() };
        StoreProfile(p); string file = Saved().Single(); p = ReadProfile(file);
        WriteLocal(PolicyPath(file), Json().Serialize(new Policy { Selection = RuleId(p), Extra = new List<string> { second } }));
        Require(ResultsFor(file).Destinations.Count == 0, "No results before the first backup");

        var plan = new Scope(p).Scan();
        ProfileBackup(file, p, plan, new Job());
        var saved = ResultsFor(file).Destinations;
        Require(saved.Count == 2 && saved.All(x => x.Error == null && x.Success == x.Attempt && x.Files == 1 && x.Bytes == 8 && x.Volume == VolumeAt(root).Id && x.Selection == RuleId(p) && x.Fingerprint == Fingerprint(plan)) && saved.Single(x => x.Path == primary).Folder == Path.GetFileName(Backups(primary).Single()), "Result saved per destination");
        Require(Saved().Single() == file, "Results are not listed as profiles");

        string success = saved.Single(x => x.Path == second).Success;
        Directory.Move(second, second + "-away"); File.WriteAllText(slot, "123456789");
        bool failed = false;
        try { ProfileBackup(file, p, new Scope(p).Scan(), new Job()); } catch (IOException) { failed = true; }
        saved = ResultsFor(file).Destinations;
        var lost = saved.Single(x => x.Path == second); var kept = saved.Single(x => x.Path == primary);
        Require(failed && kept.Error == null && kept.Bytes == 9 && lost.Error != null && lost.Success == success && lost.Fingerprint != kept.Fingerprint, "Failed drive keeps its last good result");

        File.WriteAllText(slot, "1"); failed = false;
        try { ProfileBackup(file, p, new Scope(p).Scan(), new Job(), "", true); } catch (IOException) { failed = true; }
        Require(failed && ResultsFor(file).Destinations.All(x => x.Error.Contains("shrank")) && Backups(primary).Length == 2, "Paused automatic backup is recorded");

        var job = new Job(); job.Stop(); var before = File.ReadAllText(Path.Combine(store, ResultsName(file)));
        try { ProfileBackup(file, p, new Scope(p).Scan(), job); } catch (OperationCanceledException) { }
        Require(File.ReadAllText(Path.Combine(store, ResultsName(file))) == before, "Canceled backup leaves results unchanged");

        var list = new ProfileResults();
        var a = ResultEntry(list, @"E:\Saves", new Volume { Id = "volume:A", Label = "A" });
        var b = ResultEntry(list, @"E:\Saves", new Volume { Id = "volume:B" });
        Require(a != b && ResultEntry(list, @"G:\Saves", new Volume { Id = "volume:A" }) == a && a.Path == @"G:\Saves" && list.Destinations.Count == 2, "Rotated drives keep separate results");

        Directory.Move(second + "-away", second);
        WriteLocal(ResultsName(file), "{broken");
        ProfileBackup(file, p, new Scope(p).Scan(), new Job());
        Require(ResultsFor(file).Destinations.Count == 2, "Recover from unreadable results");
        using (File.Open(Path.Combine(store, ResultsName(file)), FileMode.Open, FileAccess.Read, FileShare.None))
            Require(ProfileBackup(file, p, new Scope(p).Scan(), new Job()).Contains("status could not be saved"), "Backup succeeds when its status cannot be saved");
        ForgetResults(file);
        Require(!File.Exists(Path.Combine(store, ResultsName(file))), "Results removed with the profile");
    }
}
