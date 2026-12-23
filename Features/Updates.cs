using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using F = System.Windows.Forms;
partial class Savepunkt
{
    const string ReleasePage = "https://github.com/rswatne/Savepunkt/releases";
    static string UpdateStatus = "Not checked";
    static string ReleaseText(string json)
    {
        var fields = Json().Deserialize<Dictionary<string, object>>(json); Version next;
        if (!Version.TryParse(Convert.ToString(fields["tag_name"]).TrimStart('v', 'V'), out next)) throw new FormatException();
        return next > new Version(AppVersion) ? "New release available   ·   " + next : "Up to date   ·   " + AppVersion;
    }
    static async Task CheckRelease()
    {
        UpdateStatus = "Checking GitHub…";
        try
        {
            using (var http = new System.Net.Http.HttpClient())
            {
                http.Timeout = TimeSpan.FromSeconds(12); http.DefaultRequestHeaders.UserAgent.ParseAdd("Savepunkt/" + AppVersion);
                UpdateStatus = ReleaseText(await http.GetStringAsync("https://api.github.com/repos/rswatne/Savepunkt/releases/latest"));
            }
        }
        catch { UpdateStatus = "No public result. Check Releases in a signed-in browser."; }
    }
}
