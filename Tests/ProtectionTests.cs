using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

partial class Savepunkt
{
    static void UntilDesktop(Func<bool> ready)
    {
        var until = DateTime.UtcNow.AddSeconds(12);
        while (!ready() && DateTime.UtcNow < until)
        {
            var frame = new System.Windows.Threading.DispatcherFrame();
            w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            System.Threading.Thread.Sleep(15);
        }
        Require(ready(), "Desktop state reached");
    }
    static void TrayTests()
    {
        store = Directory.CreateDirectory(Path.GetFullPath(@"work\tray")).FullName;
        prefs = new Options { StartHidden = true, CloseToTray = true, Updates = false };
        SaveOptions();
        Desktop(new[]{"--scheduled"}); w.ShowActivated = false; w.Show();
        UntilDesktop(() => tray.Visible && !w.IsVisible);
        ShowMain(); w.Close();
        UntilDesktop(() => tray.Visible && !w.IsVisible);
        ShowMain(); Require(w.IsVisible && !tray.Visible,"Restore window after close to tray");
        DriveMessageTest();
        QuitDesktop(); Require(!w.IsVisible && exiting,"Exit bypasses close to tray");
    }
    static void ProtectionTests()
    {
        var previous = store; var prior = prefs;
        var root = Path.GetFullPath(@"work\protection-" + Guid.NewGuid().ToString("N").Substring(0,6));
        try
        {
            prefs = new Options { CloseToTray = true, StartWithWindows = true, StartHidden = true };
            store = Directory.CreateDirectory(Path.Combine(root,"data")).FullName;
            SaveOptions(); prefs = new Options(); ReadOptions();
            Require(prefs.CloseToTray && prefs.StartWithWindows && prefs.StartHidden && prefs.Frequency == "Off","Independent desktop options");
            var dialog = (Window)ReadWindow("Settings");
            var registrations = new List<bool>();
            var refresh = BindDesktopOptions(dialog, registrations.Add);
            var boxes = ((StackPanel)dialog.FindName("DesktopPanel")).Children.OfType<CheckBox>().ToArray();
            Require(boxes.Length == 4 && boxes[0].IsChecked == true && boxes[1].IsEnabled, "Startup controls on Settings");
            foreach (var box in boxes)
            {
                box.IsChecked = !box.IsChecked;
                box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent,box));
            }
            prefs = new Options(); ReadOptions();
            Require(!prefs.StartWithWindows && !prefs.StartHidden && prefs.Tray && !prefs.CloseToTray && registrations.SequenceEqual(new[]{false}), "Immediate tray settings persistence");
            prefs.Frequency = "At sign-in"; refresh();
            Require(!boxes[0].IsEnabled && boxes[0].IsChecked == true && boxes[1].IsEnabled, "Sign-in backup keeps startup enabled");
            bool wasPortable = portable;
            try {
                portable = true; refresh();
                Require(!boxes[0].IsEnabled && !boxes[1].IsEnabled && boxes[2].IsEnabled && boxes[3].IsEnabled, "Portable tray options");
            } finally { portable = wasPortable; }
            prefs.Frequency = "Off";
            var source = Directory.CreateDirectory(Path.Combine(root,"src")).FullName;
            var primary = Directory.CreateDirectory(Path.Combine(root,"primary")).FullName;
            var secondary = Directory.CreateDirectory(Path.Combine(root,"sync folder")).FullName;
            var slot = Path.Combine(source,"slot 1.sav");
            File.WriteAllText(slot,"12345678");
            var p = new Profile { Name="Example", Target=primary, Paths=new[]{source}, Rules=new Dictionary<string,bool>{{source,true}}, Filters=new Dictionary<string,string[]>(), Labels=new Dictionary<string,string>() };
            StoreProfile(p); string file = Saved().Single(); p = ReadProfile(file);
            var scope = new Scope(p);
            var policy = new Policy { Selection=RuleId(p), Live=true, Keep=1, Extra=new List<string>{secondary} };
            WriteLocal(PolicyPath(file), Json().Serialize(policy));
            var plan = scope.Scan();
            ProfileBackup(file,p,plan,new Job(),"Before boss");
            var snap = Snapshots(scope,new List<string>()).Single();
            Require(snap.Title == "Before boss" && Managed(snap.Root) && VerifyBackup(Backups(secondary).Single(),new Job()).Count == 1,"Named snapshot and second destination");
            var now = DateTime.UtcNow; var state = new LiveState();
            Require(!state.Ready(Fingerprint(plan),5,now),"Live baseline");
            File.WriteAllText(slot,"12");
            var changed = scope.Scan();
            Require(!state.Ready(Fingerprint(changed),5,now) && state.Ready(Fingerprint(changed),5,now.AddSeconds(6)),"Live quiet period");
            bool stopped = false;
            try { ProfileBackup(file,p,changed,new Job(),"",true); } catch(IOException) { stopped = true; }
            Require(stopped && Backups(primary).Length == 1 && Risk(changed,snap) != null,"Block suspicious automatic backup");
            File.Move(slot,slot+".old");
            Require(Risk(scope.Scan(),snap).Contains("Missing"),"Missing save warning");
            File.Move(slot+".old",slot);
            File.WriteAllText(slot,"123456789");
            ProfileBackup(file,p,scope.Scan(),new Job(),"",true);
            ProfileBackup(file,p,scope.Scan(),new Job());
            var older = ExpiredCopies(primary,Path.GetFileName(file),1);
            Require(older.Length == 1 && !older.Contains(snap.Root) && ExpiredCopies(primary,"other",1).Length == 0,"Per-profile retention protects named snapshots");
            File.WriteAllText(Path.Combine(root,"42_library_600x900.jpg"),"example");
            Require(CachedArt(root,"42") != null && CachedArt(root,"..") == null,"Steam artwork matching");
            if (File.Exists(SevenZip))
            {
                string archive = Path.Combine(root,"copy.7z");
                EncryptBackup(snap.Root,archive,"fixture-123456",new Job());
                bool rejected = false;
                try { ArchiveCommand(root,"t \"" + archive + "\"","wrong-fixture-123",new Job()); }
                catch(IOException) { rejected = true; }
                Require(rejected,"Encrypted export rejects wrong password");
            }
            var key = Path.GetFileName(file);
            PollLive(); UntilDesktop(() => !probing);
            File.WriteAllText(slot, "changed once again");
            PollLive(); UntilDesktop(() => !probing);
            watches[key].Due = DateTime.UtcNow.AddSeconds(-1);
            int count = Backups(primary).Length;
            PollLive(); UntilDesktop(() => !probing);
            PollLive(); UntilDesktop(() => !probing);
            Require(Backups(primary).Length == count+1 && Backups(secondary).Length == count+1,"Live backup once after change");
            watches.Clear();
            w.Measure(new Size(955,600)); w.Arrange(new Rect(0,0,955,600)); w.UpdateLayout();
            Require(Get<Button>("Donate").IsEnabled && Get<Button>("Donate").ActualHeight > 0,"Sidebar Donate");
        }
        finally { store = previous; prefs = prior; }
    }
}
