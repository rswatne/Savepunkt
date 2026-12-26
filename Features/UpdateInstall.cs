using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Savepunkt
{
    static string UpdateAsset(Version next, bool setup)
    {
        if (next == null || next <= new Version(AppVersion) || next.Build < 0 || next.Revision >= 0)
            throw new InvalidDataException("Invalid update version.");
        return "Savepunkt-" + next + (setup ? "-Setup.exe" : ".exe");
    }

    static void VerifyUpdate(Stream input, string manifest, string name)
    {
        var entries = manifest.Split('\n').Select(x => x.TrimEnd('\r'))
            .Where(x => x.EndsWith("  " + name, StringComparison.Ordinal)).ToArray();
        using (var sha = SHA256.Create())
        {
            var hash = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
            if (entries.Length != 1 || entries[0] != hash + "  " + name)
                throw new InvalidDataException("SHA-256 verification failed.");
        }
    }

    static async Task DownloadUpdate(Version next, bool setup, string path, CancellationToken token)
    {
        var name = UpdateAsset(next, setup);
        var root = ReleasePage + "/download/v" + next + "/";
        using (var http = new HttpClient(new HttpClientHandler { SslProtocols = System.Security.Authentication.SslProtocols.Tls12 }))
        {
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Savepunkt/" + AppVersion);
            http.MaxResponseContentBufferSize = 64 * 1024 * 1024;
            using (var sums = await http.GetAsync(root + "SHA256SUMS.txt", token))
            using (var asset = await http.GetAsync(root + name, token))
            {
                var manifest = await sums.EnsureSuccessStatusCode().Content.ReadAsStringAsync();
                var bytes = await asset.EnsureSuccessStatusCode().Content.ReadAsByteArrayAsync();
                using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    await file.WriteAsync(bytes, 0, bytes.Length, token);
                    file.Position = 0;
                    VerifyUpdate(file, manifest, name);
                }
            }
        }
        if (FileVersionInfo.GetVersionInfo(path).FileVersion.Trim() != next + ".0")
            throw new InvalidDataException("Unexpected Windows file version.");
    }

    // Keep the original path for shortcuts and scheduled tasks. Windows permits
    // renaming a running image even when it cannot yet be deleted.
    static void SwapUpdate(string current, string staged, Action<string> launch)
    {
        var previous = current + "." + Guid.NewGuid().ToString("N") + ".previous";
        File.Move(current, previous);
        try
        {
            File.Move(staged, current);
            try { launch(current); }
            catch { File.Move(current, staged); throw; }
        }
        catch { File.Move(previous, current); throw; }
    }

    static void StartUpdateProcess(string file, string args)
    {
        using (var child = Process.Start(new ProcessStartInfo(file, args) {
            UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(file)
        }))
            if (child == null) throw new IOException("Could not launch the update.");
    }

    static void InstallUpdate(Window owner, Version next)
    {
        var main = Get<Grid>("Main");
        if (next == null || occupied || changingStore || !main.IsEnabled) return;
        var current = typeof(Savepunkt).Assembly.Location;
        var folder = Path.GetDirectoryName(current);
        bool setup = !portable && CI.Equals(Path.GetFileName(current), "Savepunkt.exe") &&
            Directory.EnumerateFiles(folder, "unins???.dat").Any();
        var stageFolder = setup ? Path.Combine(Path.GetTempPath(), "Savepunkt-" + Guid.NewGuid().ToString("N")) : folder;
        var staged = Path.Combine(stageFolder, "Savepunkt-" + Guid.NewGuid().ToString("N") + ".exe");
        StackPanel body, actions;
        var dialog = Sheet("Update to Savepunkt " + next, out body, out actions);
        dialog.Owner = owner;
        dialog.Width = 530; dialog.Height = 350;
        var status = Note(body, "Downloading and verifying " + UpdateAsset(next, setup) + "…", true);
        Note(body, setup ? "Setup will reopen Savepunkt after installation." :
            "Savepunkt will restart in the same folder. The previous executable will be kept as a .previous file.");
        Note(body, "Your backups, profiles and settings will stay in place.");
        bool ready = false, running = true;
        using (var cancel = new CancellationTokenSource())
        {
            var stop = Act(actions, "Cancel", cancel.Cancel);
            dialog.Closing += (s,e) => { if (running) { e.Cancel = true; cancel.Cancel(); } };
            dialog.Loaded += async (s,e) =>
            {
                try
                {
                    if (setup) Directory.CreateDirectory(stageFolder);
                    await Task.Run(() => DownloadUpdate(next, setup, staged, cancel.Token));
                    cancel.Token.ThrowIfCancellationRequested();
                    CheckStorage();
                    SaveProfile(activeName, "session.json");
                    // The new copy waits for this one to exit instead of showing it.
                    if (instance != null) instance.StopListening();
                    if (setup)
                        StartUpdateProcess(staged, "/SILENT /NORESTART /NOCLOSEAPPLICATIONS /SAVEUPDATE=1 /DIR=\"" + folder + "\"");
                    else SwapUpdate(current, staged, path => StartUpdateProcess(path, ""));
                    ready = true;
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { MessageBox.Show(dialog, ex.Message + "\nTry again or use View release.", "Update failed"); }
                finally
                {
                    running = false;
                    if (!ready) ListenForLaunch();
                    dialog.Close();
                }
            };
            occupied = true;
            try { dialog.ShowDialog(); }
            finally
            {
                occupied = false;
                if (!ready)
                {
                    try { File.Delete(staged); if (setup) Directory.Delete(stageFolder); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }
        if (ready) QuitDesktop();
    }
}
