using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class Savepunkt
{
    static void Explore(Window owner, string root, Dictionary<string,string> map)
    {
        StackPanel b,a; var d = Sheet("Backup Explorer", out b, out a); d.Owner = owner;
        var search = LabeledInput(b,"Filter by folder or file name", "");
        var row = new DockPanel(); b.Children.Add(row);
        string folder = "";
        var location = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8) };
        var list = new ListBox { Height = 244, SelectionMode = SelectionMode.Extended, Foreground = Paint("19243F"), Background = Paint("F4F7FF") };
        Action show = () => {
            location.Text = Path.GetFileName(root) + "\\" + folder;
            var keys = map.Keys.Where(x => x.StartsWith(folder,StringComparison.OrdinalIgnoreCase)).Select(x => x.Substring(folder.Length));
            if (search.Text.Length > 0) keys = keys.Where(x => x.IndexOf(search.Text,StringComparison.OrdinalIgnoreCase) >= 0);
            else keys = keys.Select(x => x.Contains("\\") ? x.Substring(0,x.IndexOf('\\')+1) : x);
            list.ItemsSource = keys.Distinct(CI).OrderByDescending(x => x.EndsWith("\\")).ThenBy(x => x,CI).ToArray();
        };
        Act(row, "Up", () => { if (folder != "") folder = folder.Substring(0,folder.TrimEnd('\\').LastIndexOf('\\')+1); search.Clear(); show(); });
        row.Children.Add(location);
        b.Children.Add(list); Note(b,"Double-click a folder to open it. Select files or folders with Ctrl or Shift.");
        list.MouseDoubleClick += (s,e) => {
            string name = list.SelectedItem as string;
            if (name != null && name.EndsWith("\\")) { folder += name; show(); }
        };
        search.TextChanged += (s,e) => show(); show();
        Action<bool> restore = elsewhere => {
            var keys = list.SelectedItems.Cast<string>().Select(x => folder+x).ToArray();
            if (keys.Length == 0) throw new IOException("Select files or folders first.");
            var exact = new HashSet<string>(keys,CI);
            var folders = keys.Where(k => k.EndsWith("\\")).ToArray();
            var subset = map.Where(pair => exact.Contains(pair.Key) || folders.Any(k => pair.Key.StartsWith(k,StringComparison.OrdinalIgnoreCase))).ToDictionary(x => x.Key,x => x.Value,CI);
            var target = elsewhere ? Pick() : null;
            if (!elsewhere || target != null) ReviewRestore(d,root,subset,"",target);
        };
        Act(a,"Close",d.Close); Act(a,"Extract elsewhere",()=>restore(true)); Act(a,"Restore selection",()=>restore(false),true);
        d.ShowDialog();
    }

    static string SevenZip { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"7-Zip\7z.exe"); } }
    static void ArchiveCommand(string root, string arguments, string password, Job job)
    {
        if (password.Length < 12 || password.Any(c => c < 33 || c > 126)) throw new IOException("Use at least 12 printable ASCII characters without spaces.");
        var info = new ProcessStartInfo(SevenZip,arguments) {
            WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        using (var proc = Process.Start(info))
        {
            proc.BeginOutputReadLine(); proc.BeginErrorReadLine();
            using (var input = proc.StandardInput)
            {
                var bytes = System.Text.Encoding.ASCII.GetBytes(password + "\n");
                input.BaseStream.Write(bytes,0,bytes.Length);
                Array.Clear(bytes,0,bytes.Length);
            }
            while (!proc.WaitForExit(250))
                if (job.Cancel) { proc.Kill(); proc.WaitForExit(); job.Check(); }
            if (proc.ExitCode != 0) throw new IOException("7-Zip could not create or verify the encrypted archive.");
        }
    }
    static List<string> EncryptBackup(string root, string output, string password, Job job)
    {
        if (Under(output,root) || LinkedParent(Path.GetDirectoryName(output)) || File.Exists(output))
            throw new IOException("Choose a new file outside the backup.");
        if (VerifyBackup(root,job).Count != 1) throw new IOException("Backup verification failed.");
        var paths = Index(root).Keys.Concat(Meta.Where(x => File.Exists(Path.Combine(root,x)))).ToArray();
        foreach (var path in paths) SafePayload(root,path);
        var list = Path.GetTempFileName();
        string tmp = output + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            File.WriteAllLines(list,paths,new System.Text.UTF8Encoding(false));
            job.Current = "Encrypting…";
            ArchiveCommand(root,"a -t7z -mhe=on -p -spd -scsUTF-8 \"" + tmp + "\" @\"" + list + "\"",password,job);
            job.Current = "Testing encrypted archive…";
            ArchiveCommand(root,"t \"" + tmp + "\"",password,job);
            job.Check(); File.Move(tmp,output);
            return new List<string> { "Encrypted archive verified", output };
        }
        finally { File.Delete(list); if (File.Exists(tmp)) File.Delete(tmp); }
    }
    static void EncryptedExport(Window owner,string root)
    {
        if (!File.Exists(SevenZip)) throw new IOException("Install 7-Zip in Program Files to export encrypted archives.");
        StackPanel b,a; var d = Sheet("Encrypted export",out b,out a); d.Owner = owner;
        Note(b,"Create an encrypted 7z archive using installed 7-Zip. The original stays unencrypted. Extract with 7-Zip before restoring.",true);
        Note(b,"Use at least 12 printable ASCII characters without spaces. Savepunkt cannot recover your password.");
        var pass = new PasswordBox { Padding = new Thickness(8) }; b.Children.Add(pass);
        Note(b,"Repeat password"); var repeat = new PasswordBox { Padding = new Thickness(8) }; b.Children.Add(repeat);
        Act(a,"Cancel",d.Close);
        Act(a,"Export encrypted",()=>{
            if (pass.Password != repeat.Password) throw new IOException("Passwords do not match.");
            var save = new Microsoft.Win32.SaveFileDialog { Filter = "Encrypted archive|*.7z", FileName = Path.GetFileName(root)+".7z" };
            if (save.ShowDialog(d) != true) return;
            string password = pass.Password; pass.Clear(); repeat.Clear(); d.Close();
            RunTool(owner,"Encrypted export",j => EncryptBackup(root,save.FileName,password,j));
        },true);
        d.ShowDialog();
    }
}
