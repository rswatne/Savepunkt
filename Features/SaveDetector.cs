using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using F = System.Windows.Forms;
partial class Savepunkt
{
    static FileSystemWatcher Observe(string path, Action<string> changed)
    {
        var fs = new FileSystemWatcher(path) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
        fs.Created += (s, e) => changed(e.FullPath); fs.Changed += (s, e) => changed(e.FullPath); fs.Renamed += (s, e) => changed(e.FullPath);
        fs.EnableRaisingEvents = true; return fs;
    }
    class SaveEvent
    {
        public string FileName, Activity, Game, Writer = "Unknown";
        public DateTime When = DateTime.Now;
        public bool Likely;
    }
    static bool Noise(string path)
    {
        return System.Text.RegularExpressions.Regex.IsMatch(path, @"(?i)(\\(logs?|cache|code cache|gpucache|webcache|shadercache|temp|tmp|crashdumps|node_modules|\.git|savepunkt)\\|\\(desktop\.ini|thumbs\.db)$|\.(tmp|log|etl|dmp|crdownload|part|lock|lck|bak\.tmp|log\.\d+)$)");
    }
    static void Recognize(SaveEvent item)
    {
        item.Likely = extensions.Contains(Path.GetExtension(item.FileName));
        var dir = Path.GetDirectoryName(item.FileName);
        string title = null;
        while (!string.IsNullOrEmpty(dir))
        {
            var name = Path.GetFileName(dir);
            if (markers.Contains(name)) item.Likely = true;
            if (titles.TryGetValue(dir, out title)) { item.Game = title; item.Likely = true; return; }
            if (Number(name) && titles.TryGetValue(name, out title))
            {
                var parent = Path.GetDirectoryName(dir);
                if (parent != null && (known.ContainsKey(parent) || dir.IndexOf(@"\userdata\", StringComparison.OrdinalIgnoreCase) >= 0 || dir.IndexOf(@"\Steam\", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    item.Game = title; item.Likely = true; return;
                }
            }
            if (known.TryGetValue(dir, out title)) { item.Game = title + " folder"; item.Likely = true; return; }
            dir = Path.GetDirectoryName(dir);
        }
        item.Game = item.Likely ? "Possible save" : "Other change";
    }
    static string WriterFromEvent(string xml, string path)
    {
        var doc = new System.Xml.XmlDocument(); doc.XmlResolver = null; doc.LoadXml(xml);
        var values = new Dictionary<string, string>();
        foreach (System.Xml.XmlElement el in doc.GetElementsByTagName("Data")) values[el.GetAttribute("Name")] = el.InnerText;
        string file, mask, process;
        if (!values.TryGetValue("ObjectName", out file) || !file.Equals(path, StringComparison.OrdinalIgnoreCase) || !values.TryGetValue("AccessMask", out mask) || !values.TryGetValue("ProcessName", out process) || string.IsNullOrWhiteSpace(process)) return null;
        if ((Convert.ToUInt32(mask, 16) & 6) == 0) return null;
        return Path.GetFileName(process);
    }
    static Dictionary<SaveEvent, string> AuditWrites(SaveEvent[] events)
    {
        var hits = new Dictionary<SaveEvent, string>();
        if (events.Length == 0) return hits;
        try
        {
            var map = events.GroupBy(x => x.FileName, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var query = new System.Diagnostics.Eventing.Reader.EventLogQuery("Security", System.Diagnostics.Eventing.Reader.PathType.LogName, "*[System[(EventID=4663) and TimeCreated[timediff(@SystemTime) <= 10000]]]") { ReverseDirection = true };
            using (var reader = new System.Diagnostics.Eventing.Reader.EventLogReader(query))
            {
                for (int i = 0; i < 256; i++)
                {
                    using (var record = reader.ReadEvent())
                    {
                        if (record == null) break;
                        if (!record.TimeCreated.HasValue) continue;
                        var props = record.Properties; if (props.Count < 7) continue;
                        SaveEvent item;
                        if (!map.TryGetValue(Convert.ToString(props[6].Value), out item) || Math.Abs((record.TimeCreated.Value - item.When).TotalSeconds) > 3) continue;
                        var writer = WriterFromEvent(record.ToXml(), item.FileName); if (writer == null) continue;
                        if (hits.ContainsKey(item) && hits[item] != writer) hits[item] = "Multiple writers"; else hits[item] = writer;
                    }
                }
            }
        }
        catch { }
        return hits;
    }
    class ProcessChoice
    {
        public int Id; public DateTime Started; public string Name;
        public override string ToString() { return Name + "   ·   PID " + Id; }
        public System.Diagnostics.Process Connect()
        {
            var p = System.Diagnostics.Process.GetProcessById(Id);
            try { if (p.StartTime != Started || p.HasExited) throw new Exception("The process has ended. Refresh the list."); return p; }
            catch { p.Dispose(); throw; }
        }
    }
    class Detector
    {
        public Window view;
        StackPanel body, actions, folders;
        Button start, stop, review, plus, useSelected, refresh;
        TextBlock status, processInfo;
        CheckBox smart, audit, auto;
        ComboBox games;
        ListBox results;
        List<string> roots = new List<string>();
        List<FileSystemWatcher> monitors = new List<FileSystemWatcher>();
        System.Collections.Concurrent.ConcurrentDictionary<string, SaveEvent> queue = new System.Collections.Concurrent.ConcurrentDictionary<string, SaveEvent>(StringComparer.OrdinalIgnoreCase);
        List<SaveEvent> recent = new List<SaveEvent>();
        System.Windows.Threading.DispatcherTimer pulse = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        System.Diagnostics.Process game;
        volatile bool noisy, lost;
        bool active, checking, disposed, armed, finished;
        DateTime? exited;
        string[] sources;
        int skipped;
        public Detector()
        {
            view = Sheet("Save Detector", out body, out actions); view.Width = Math.Min(920, SystemParameters.WorkArea.Width); view.Height = Math.Min(840, SystemParameters.WorkArea.Height);
            var toolbar = new WrapPanel(); body.Children.Add(toolbar);
            plus = Act(toolbar, "＋ Watch folder", () => { var p = Pick(); if (p != null) Include(p); });
            useSelected = Act(toolbar, "Use selected folders", () => { foreach (var path in Selected().Where(x => !directFiles.Contains(x))) Include(path); });
            folders = new StackPanel(); body.Children.Add(folders);
            Note(body, "Watch multiple folders and their subfolders. Start monitoring, save in your game, then stop to review the changes.");
            smart = Option("Hide logs, caches and temporary files", true);
            audit = Option("Match file writers using existing Windows audit records", false);
            Note(body, "Writer stays Unknown without matching write events. The selected process below is an exit trigger, not proof that it wrote a file.");
            var line = new DockPanel { Margin = new Thickness(0, 8, 0, 8) }; body.Children.Add(line);
            refresh = Act(line, "Refresh games", LoadGames); DockPanel.SetDock(refresh, Dock.Right);
            games = new ComboBox { MinHeight = 32, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 4, 8, 4), MaxDropDownHeight = 240 };
            line.Children.Add(games);
            auto = Option("Back up the current selection once when the selected game exits", false);
            processInfo = Note(body, Selected().Length + (Selected().Length == 1 ? " selected source   ·   " : " selected sources   ·   ") + (dest ?? "No backup destination selected"));
            status = Note(body, "Ready", true);
            results = new ListBox { Height = 210, Background = Paint("F4F7FF"), Foreground = Paint("19243F"), BorderThickness = new Thickness(0), SelectionMode = SelectionMode.Multiple };
            ScrollViewer.SetHorizontalScrollBarVisibility(results, ScrollBarVisibility.Disabled); body.Children.Add(results);
            Note(body, "Select changed files to add their parent folders to the main list. Added folders are not automatically checked. The latest 500 paths are shown.");
            Act(actions, "Close", view.Close);
            review = Act(actions, "Add selected folders", Review); review.IsEnabled = false;
            stop = Act(actions, "Stop", () => Stop(false)); stop.IsEnabled = false;
            start = Act(actions, "Start monitoring", Start, true);
            view.Closed += (s, e) => { disposed = true; Shutdown(); };
            pulse.Tick += (s, e) => Tick();
            LoadGames();
        }
        CheckBox Option(string text, bool value)
        {
            var box = new CheckBox { Content = text, Foreground = Paint("19243F"), IsChecked = value, Margin = new Thickness(3, 5, 3, 5) }; body.Children.Add(box); return box;
        }
        public void Include(string path)
        {
            if (path.Length <= 3 || !Directory.Exists(path) || LinkedParent(path)) throw new Exception("Choose a local subfolder without links.");
            if (roots.Any(p => Under(path, p))) return;
            roots.RemoveAll(p => Under(p, path)); roots.Add(path); RenderRoots();
        }
        void RenderRoots()
        {
            folders.Children.Clear();
            foreach (var p in roots)
            {
                var line = new DockPanel(); folders.Children.Add(line);
                var remove = Act(line, "Remove", () => { roots.Remove(p); RenderRoots(); }); DockPanel.SetDock(remove, Dock.Right); Note(line, p);
            }
        }
        void LoadGames()
        {
            var list = new List<ProcessChoice>(); int own; using (var current = System.Diagnostics.Process.GetCurrentProcess()) own = current.Id;
            foreach (var p in System.Diagnostics.Process.GetProcesses()) using (p) try
                    {
                        if (p.MainWindowHandle == IntPtr.Zero || p.Id == own) continue;
                        list.Add(new ProcessChoice { Id = p.Id, Started = p.StartTime, Name = p.ProcessName });
                    }
                    catch { }
            games.Items.Clear(); games.Items.Add("No game selected · monitor only");
            foreach (var entry in list.OrderBy(x => x.Name)) games.Items.Add(entry);
            games.SelectedIndex = 0;
        }
        public void Capture(string path, string activity)
        {
            if (Under(path, store) || noisy && Noise(path)) { System.Threading.Interlocked.Increment(ref skipped); return; }
            if (queue.Count >= 4000) { lost = true; return; }
            queue[path] = new SaveEvent { FileName = path, Activity = activity };
        }
        public void Watch(string path)
        {
            var fs = new FileSystemWatcher(path) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size, InternalBufferSize = 32768 };
            fs.Created += (s, e) => Capture(e.FullPath, "Created"); fs.Changed += (s, e) => Capture(e.FullPath, "Updated"); fs.Renamed += (s, e) => Capture(e.FullPath, "Renamed");
            fs.Error += (s, e) => lost = true;
            monitors.Add(fs); fs.EnableRaisingEvents = true;
        }
        public void Start()
        {
            if (roots.Count == 0) throw new Exception("Add a folder to watch first.");
            var choice = games.SelectedItem as ProcessChoice;
            armed = auto.IsChecked == true; sources = Selected();
            if (armed)
            {
                if (choice == null || sources.Length == 0 || string.IsNullOrEmpty(dest) || !Directory.Exists(dest)) throw new Exception("First select backup folders and a destination on the main screen. Then choose a running game.");
                if (sources.Any(p => Under(dest, p)) || LinkedParent(dest)) throw new Exception("Choose a separate destination without links.");
                if (MessageBox.Show(view, "When " + choice.Name + " exits, back up the selected folders to " + dest + "?\n\n" + string.Join("\n", sources.Take(12)) + (sources.Length > 12 ? "\n…" : "") + "\n\nThis is one unencrypted backup. It includes your current selection, not every monitored file. Closing Save Detector or clicking Stop cancels the trigger.", "Confirm backup on exit", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
            }
            try
            {
                if (choice != null) game = choice.Connect();
                noisy = smart.IsChecked == true;
                foreach (var root in roots) Watch(root);
                active = true; start.IsEnabled = plus.IsEnabled = useSelected.IsEnabled = refresh.IsEnabled = games.IsEnabled = folders.IsEnabled = smart.IsEnabled = auto.IsEnabled = audit.IsEnabled = false;
                stop.IsEnabled = true; status.Text = "Monitoring…"; pulse.Start();
            }
            catch { Shutdown(); throw; }
        }
        void Render(SaveEvent item, ListBoxItem row)
        {
            var label = new StackPanel { Margin = new Thickness(6, 3, 0, 4) };
            Note(label, item.When.ToString("HH:mm:ss") + "   ·   " + item.Activity + "   ·   " + item.Game + "   ·   Writer: " + item.Writer);
            var text = Note(label, item.FileName); text.FontSize = 12; text.Margin = new Thickness(2, 0, 2, 2);
            row.Content = label; row.ToolTip = item.FileName;
        }
        public void Drain()
        {
            foreach (var key in queue.Keys.Take(500))
            {
                SaveEvent item; if (!queue.TryRemove(key, out item)) continue;
                if (Directory.Exists(key)) continue;
                Recognize(item);
                var old = recent.FindIndex(x => x.FileName.Equals(key, StringComparison.OrdinalIgnoreCase));
                bool selected = old >= 0 && ((ListBoxItem)results.Items[old]).IsSelected;
                if (old >= 0) { recent.RemoveAt(old); results.Items.RemoveAt(old); }
                var row = new ListBoxItem { Tag = item, HorizontalContentAlignment = HorizontalAlignment.Stretch }; Render(item, row);
                recent.Insert(0, item); results.Items.Insert(0, row); row.IsSelected = selected;
                if (recent.Count > 500) { recent.RemoveAt(500); results.Items.RemoveAt(500); lost = true; }
            }
        }
        async void CheckWriters()
        {
            if (checking || audit.IsChecked != true) return;
            var candidates = recent.Where(x => x.Writer == "Unknown" && (DateTime.Now - x.When).TotalSeconds < 6).Take(50).ToArray();
            if (candidates.Length == 0) return;
            checking = true;
            try
            {
                var matches = await Task.Run(() => AuditWrites(candidates)); if (disposed) return;
                foreach (var match in matches) { int idx = recent.IndexOf(match.Key); if (idx >= 0) { match.Key.Writer = match.Value; Render(match.Key, (ListBoxItem)results.Items[idx]); } }
            }
            finally { checking = false; }
        }
        public void Tick()
        {
            if (!active) return;
            Drain(); CheckWriters();
            status.Text = "Live   ·   " + recent.Count + " paths   ·   " + recent.Count(x => x.Likely) + " possible saves   ·   " + skipped + " filtered events" + (lost ? "   ·   Some events omitted" : "");
            if (game == null) return;
            try
            {
                if (game.HasExited)
                {
                    if (!exited.HasValue) exited = DateTime.Now;
                    status.Text = "Game closed. Waiting for final writes…";
                    if ((DateTime.Now - exited.Value).TotalSeconds >= 3) Stop(armed);
                }
            }
            catch { Stop(false); status.Text = "Process status unavailable. Automatic backup canceled."; }
        }
        public void Shutdown()
        {
            active = false; pulse.Stop();
            foreach (var fs in monitors) fs.Dispose(); monitors.Clear();
            if (game != null) { game.Dispose(); game = null; }
        }
        public async void Stop(bool backup)
        {
            if (!active || finished) return;
            finished = true; Shutdown(); stop.IsEnabled = false;
            Drain(); CheckWriters(); review.IsEnabled = recent.Count > 0;
            status.Text = "Stopped   ·   " + recent.Count + " paths" + (lost || !queue.IsEmpty ? "   ·   Some changes may be missing" : "");
            if (!backup) return;
            view.IsEnabled = false; status.Text = "Preparing backup…";
            try
            {
                var plan = await Task.Run(() => Prepare(sources)); if (disposed) return;
                var problem = Problem(plan, dest); if (problem != "") throw new Exception(problem);
#if CHECK
 if(testCallback!=null){testCallback(plan);return;}
#endif
                Remember(); view.Close(); await w.Dispatcher.InvokeAsync(new Action(() => BeginJob(plan)));
            }
            catch (Exception e) { status.Text = "Backup could not start. " + e.Message; Say(status.Text); }
            finally { if (!disposed) view.IsEnabled = true; }
        }
        public void Review()
        {
            var dirsFound = results.SelectedItems.Cast<ListBoxItem>().Select(i => Path.GetDirectoryName(((SaveEvent)i.Tag).FileName)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (dirsFound.Length == 0) throw new Exception("Select at least one changed file.");
            foreach (var p in dirsFound) if (Directory.Exists(p) && !LinkedParent(p)) Add(p, false);
            Get<TextBox>("Filter").Clear(); Count(); Say("Review detected folders and check those you want to back up."); view.Close();
        }
#if CHECK
 Action<Plan> testCallback;
 public void TestArm(ProcessChoice choice,string root,Action<Plan> callback){testCallback=callback;game=choice.Connect();armed=true;sources=new[]{root};active=true;}
#endif
        public int CountFound() { return recent.Count; }
#if DEMO
 public void DemoView(){
 roots.Add(@"C:\Users\Demo\Saved Games");RenderRoots();
 Capture(@"C:\Users\Demo\Saved Games\Demo Game\SaveGames\slot_01.sav","Updated");
 Capture(@"C:\Users\Demo\Saved Games\Demo Game\SaveGames\profile.sav","Created");
 Drain();status.Text="Live   ·   2 paths   ·   2 possible saves   ·   6 filtered events";
 start.IsEnabled=false;stop.IsEnabled=true;
 var canvas=new Border{Width=920,Height=825,Background=view.Background};var content=(UIElement)view.Content;view.Content=null;canvas.Child=content;view.Content=canvas;
 canvas.Measure(new Size(920,825));canvas.Arrange(new Rect(0,0,920,825));canvas.UpdateLayout();
 var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(920,825,96,96,System.Windows.Media.PixelFormats.Pbgra32);
 bitmap.Render(canvas);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using(var stream=File.Create("outputs/Save-Detector.png"))png.Save(stream);
 }
#endif
    }
    static void Monitor()
    {
        try { var detector = new Detector(); detector.view.ShowDialog(); } catch (Exception ex) { Say(ex.Message); }
    }
}
