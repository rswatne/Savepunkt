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
    const string DonationUrl = "https://www.paypal.com/donate/?business=3VU6UEE3E5K6Q&no_recurring=0&item_name=development&currency_code=NOK";
    static void BindDonation(Window dialog)
    {
        var button = (Button)dialog.FindName("Donate");
        var hint = (TextBlock)dialog.FindName("DonationHint");
        Uri uri;
        if (!Uri.TryCreate(DonationUrl, UriKind.Absolute, out uri) || uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo != "" ||
           !(new[] { "www.paypal.com", "paypal.com", "paypal.me", "www.paypal.me" }).Contains(uri.Host) || uri.AbsolutePath == "/")
        {
            button.IsEnabled = false;
            if (hint != null) hint.Text = "Donation link unavailable.";
            return;
        }
        button.ToolTip = uri.AbsoluteUri;
        button.Click += (sender, e) =>
        {
            try
            {
                using (var browser = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })) { }
            }
            catch (Exception)
            {
                MessageBox.Show(dialog, "Could not open your browser. Check your default browser settings and try again.", "Savepunkt");
            }
        };
    }
    static Window SettingsWindow()
    {
        var d = (Window)ReadWindow("Settings"); DialogTheme(d); BindStorage(d); BindDonation(d);
        var panel = (StackPanel)d.FindName("UpdatesPanel");
        var automatic = Field(panel, "Check for updates when Savepunkt opens", prefs.Updates);
        automatic.Click += (s, e) =>
        {
            bool previous = prefs.Updates;
            prefs.Updates = automatic.IsChecked == true;
            try { SaveOptions(); }
            catch (Exception ex) { automatic.IsChecked = prefs.Updates = previous; MessageBox.Show(d, ex.Message, "Savepunkt"); }
        };
        BindUpdates(d, panel);
        ((Button)d.FindName("BackupPreferences")).Click += (s, e) => { Preferences(d); automatic.IsChecked = prefs.Updates; };
        var label = (TextBlock)d.FindName("CurrentFolder");
        Action refresh = () => label.Text = dest ?? "No destination selected";
        refresh();
        ((Button)d.FindName("ChangeFolder")).Click += (s, e) =>
        {
            var path = Pick(); if (path == null) return;
            dest = path; Get<TextBlock>("PathLabel").Text = path; refresh();
        };
        ((TextBox)d.FindName("Terms")).Text = Resource("license");
        return d;
    }
}
