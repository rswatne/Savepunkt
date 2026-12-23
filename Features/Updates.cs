using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Savepunkt
{
    const string ReleasePage = "https://github.com/rswatne/Savepunkt/releases";
    const string LatestApi = "https://api.github.com/repos/rswatne/Savepunkt/releases/latest";
    static string UpdateStatus = "Not checked";
    static Version availableRelease;
    static Task<Version> pendingCheck;

    static Version NewerRelease(string json)
    {
        var fields = Json().Deserialize<Dictionary<string, object>>(json);
        object flag;
        if ((fields.TryGetValue("draft", out flag) && Convert.ToBoolean(flag)) ||
            (fields.TryGetValue("prerelease", out flag) && Convert.ToBoolean(flag))) return null;
        Version next;
        string tag = Convert.ToString(fields["tag_name"]).TrimStart('v', 'V');
        if (!Version.TryParse(tag, out next) || next.Build < 0 || next.Revision >= 0) throw new FormatException();
        return next > new Version(AppVersion) ? next : null;
    }

    static async Task<Version> FetchRelease()
    {
        using (var http = new HttpClient(new HttpClientHandler { SslProtocols = System.Security.Authentication.SslProtocols.Tls12 }))
        {
            http.Timeout = TimeSpan.FromSeconds(10);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Savepunkt/" + AppVersion);
            return NewerRelease(await http.GetStringAsync(LatestApi));
        }
    }

    static async Task<Version> CheckRelease()
    {
        UpdateStatus = "Checking GitHub…";
        var request = pendingCheck ?? (pendingCheck = FetchRelease());
        try
        {
            availableRelease = await request;
            UpdateStatus = availableRelease == null ? "Up to date   ·   " + AppVersion : "Update available   ·   " + availableRelease;
            return availableRelease;
        }
        catch
        {
            availableRelease = null;
            UpdateStatus = "Could not check GitHub. Try again later.";
            return null;
        }
        finally { if (pendingCheck == request) pendingCheck = null; }
    }

    static void OpenRelease(Version version)
    {
        string url = version == null ? ReleasePage : ReleasePage + "/tag/v" + version;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { MessageBox.Show("Open this address in your browser:\n" + url, "Savepunkt"); }
    }

    static void ShowUpdate(Version next)
    {
        if (next == null || w.Dispatcher.HasShutdownStarted) return;
        Get<TextBlock>("UpdateMessage").Text = "Savepunkt " + next + " is available.\nYou are using " + AppVersion + ".";
        Get<Button>("ViewRelease").Tag = next;
        Get<Border>("UpdateNotice").Visibility = Visibility.Visible;
    }

    static void BindUpdates(Window owner, Panel panel)
    {
        var status = Note(panel, UpdateStatus);
        var row = new WrapPanel(); panel.Children.Add(row);
        var check = Act(row, "Check for updates", () => { });
        var link = Act(row, availableRelease == null ? "GitHub Releases" : "View release", () => OpenRelease(availableRelease));
        var install = Act(row, "Update now", () => InstallUpdate(owner, availableRelease), true);
        install.Visibility = availableRelease == null ? Visibility.Collapsed : Visibility.Visible;
        check.Click += async (s, e) =>
        {
            check.IsEnabled = false;
            status.Text = "Checking GitHub…";
            await CheckRelease();
            if (!owner.IsLoaded) return;
            status.Text = UpdateStatus;
            install.Visibility = availableRelease == null ? Visibility.Collapsed : Visibility.Visible;
            link.Content = availableRelease == null ? "GitHub Releases" : "View release";
            check.IsEnabled = true;
        };
        if (pendingCheck != null) owner.Loaded += async (s, e) =>
        {
            if (pendingCheck != null) await CheckRelease();
            status.Text = UpdateStatus;
            install.Visibility = availableRelease == null ? Visibility.Collapsed : Visibility.Visible;
            link.Content = availableRelease == null ? "GitHub Releases" : "View release";
        };
    }
}
