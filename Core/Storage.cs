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
    static string store = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Savepunkt");
    static bool testing = false, loading;
    static HashSet<string> specialRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase); static HashSet<string> projectRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static string activeName = "Last selection";
    static System.Web.Script.Serialization.JavaScriptSerializer Json() { return new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 64000000 }; }
    public class Profile
    {
        public string Name, Target, CoverFile;
        public bool Favorite;
        public string[] Paths, ProjectRoots, SpecialRoots, DirectFiles;
        public Dictionary<string, bool> Rules;
        public Dictionary<string, string[]> Filters;
        public Dictionary<string, string> Labels;
    }
    static string localStore = store;
    static string portableStore = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");
    static bool portable, changingStore;
    const string marker = "Savepunkt.portable";
    static bool IsPortable(string data) { return File.Exists(Path.Combine(data, marker)); }
    static void StartStorage()
    {
        portable = IsPortable(portableStore);
        store = portable ? portableStore : localStore;
        if (portable && (LinkedParent(store) || Link(Path.Combine(store, marker)))) throw new IOException("Portable Data must be a regular folder, not a link.");
    }
    static void SafeWrite(string folder, string name, string data)
    {
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, name), tmp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tmp, data, System.Text.Encoding.UTF8);
            if (!File.Exists(file)) { File.Move(tmp, file); return; }
            if (Link(file)) throw new IOException("Settings file is a link.");
            try { File.Replace(tmp, file, null); }
            catch (IOException)
            {
                if (!File.Exists(tmp) || !File.Exists(file)) throw;
                var saved = file + "." + Guid.NewGuid().ToString("N") + ".previous";
                File.Move(file, saved);
                try { File.Move(tmp, file); } catch { File.Move(saved, file); throw; }
                File.Delete(saved);
            }
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
    static bool HasSavedData(string folder)
    {
        return Directory.Exists(folder) && (File.Exists(Path.Combine(folder, "session.json")) || File.Exists(Path.Combine(folder, themeFile)) || File.Exists(Path.Combine(folder, "historikk.txt")) || Directory.GetFiles(folder, "profil-*.json").Length > 0);
    }
    static void EnablePortable(bool transfer)
    {
        if (string.Equals(Path.GetFullPath(localStore), Path.GetFullPath(portableStore), StringComparison.OrdinalIgnoreCase) || LinkedParent(portableStore)) throw new IOException("Choose another location for the executable.");
        Directory.CreateDirectory(portableStore);
        if (transfer)
        {
            if (HasSavedData(portableStore)) throw new IOException("Existing portable data found. Reopen Settings to use it.");
            var stage = Path.Combine(portableStore, ".setup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            var moved = new List<string>();
            try
            {
                foreach (var src in Saved().Concat(new[] { Path.Combine(store, "historikk.txt") }).Where(File.Exists))
                {
                    if (Link(src)) throw new IOException("Cannot import a linked file.");
                    File.Copy(src, Path.Combine(stage, Path.GetFileName(src)));
                }
                SafeWrite(stage, "session.json", Json().Serialize(CurrentProfile(activeName)));
                SafeWrite(stage, themeFile, night ? "dark" : "light");
                foreach (var file in Directory.GetFiles(stage))
                {
                    var target = Path.Combine(portableStore, Path.GetFileName(file)); File.Move(file, target); moved.Add(target);
                }
                SafeWrite(portableStore, marker, "Savepunkt portable mode");
            }
            catch { foreach (var target in moved) if (File.Exists(target)) File.Move(target, Path.Combine(stage, Path.GetFileName(target))); throw; }
            finally { if (Directory.Exists(stage) && Directory.GetFileSystemEntries(stage).Length == 0) Directory.Delete(stage); }
        }
        else SafeWrite(portableStore, marker, "Savepunkt portable mode");
    }
    static void DisablePortable()
    {
        var flag = Path.Combine(portableStore, marker);
        if (!File.Exists(flag) || LinkedParent(portableStore) || Link(flag)) throw new IOException("Portable folder unavailable. Reconnect the drive.");
        File.Delete(flag);
    }
    static void BindStorage(Window d)
    {
        var text = (TextBlock)d.FindName("StorePath"); var change = (Button)d.FindName("ChangeStorage");
        text.Text = (portable ? "Portable mode is on" : "Portable mode is off") + "\n" + store;
        change.Content = portable ? "Turn off" : "Turn on";
        change.Click += (sender, args) =>
        {
            try
            {
                bool existing = !portable && HasSavedData(portableStore);
                string detail = portable ? "Keep your portable files in Data and use this PC's local settings next time." : existing ? "Use the existing portable settings in Data. They will not be overwritten." : "Copy your current selection, theme, saved profiles and history to Data beside the app. This includes private folder names and paths. The original files stay on this PC.";
                if (MessageBox.Show(d, detail + "\n\n" + (portable ? localStore : portableStore) + "\n\nSavepunkt will close. Open it again to use the new mode.", "Portable mode", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
                SaveProfile(activeName, "session.json");
                if (!portable && NeedsTask(prefs)) throw new Exception("Turn off the schedule before switching to portable mode.");
                if (!portable && (prefs.StartWithWindows || prefs.Frequency == "At sign-in")) throw new Exception("Turn off Windows startup and the sign-in schedule before switching to portable mode.");
                if (portable) DisablePortable(); else EnablePortable(!existing);
                changingStore = true; d.DialogResult = true;
            }
            catch (Exception ex) { MessageBox.Show(d, "Could not change storage. Make sure the app folder is writable.\n" + ex.Message, "Portable mode"); }
        };
    }
    static void WriteLocal(string name, string data)
    {
        CheckStorage();
        SafeWrite(store, name, data);
    }
    static void CheckStorage()
    {
        if (portable && (!IsPortable(store) || LinkedParent(store))) throw new IOException("Portable Data is unavailable. Reconnect the drive.");
    }
}
