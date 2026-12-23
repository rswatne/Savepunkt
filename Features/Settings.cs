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
    static Action BindDesktopOptions(Window owner, Action<bool> register)
    {
        var panel = (StackPanel)owner.FindName("DesktopPanel");
        var startup = Field(panel, "Start Savepunkt when I sign in to Windows", false);
        var hidden = Field(panel, "Start in the system tray at Windows sign-in", false);
        var minimize = Field(panel, "Minimize to the system tray", false);
        var close = Field(panel, "Close to the system tray when I click X", false);
        var hint = Note(panel, "");
        hint.FontSize = 12;
        hint.Foreground = Paint("425279");
        Action refresh = () =>
        {
            bool scheduled = prefs.Frequency == "At sign-in" && !portable;
            startup.IsChecked = !portable && (prefs.StartWithWindows || scheduled);
            startup.IsEnabled = !portable && !scheduled;
            hidden.IsEnabled = startup.IsChecked == true;
            hidden.IsChecked = !portable && prefs.StartHidden;
            minimize.IsChecked = prefs.Tray;
            close.IsChecked = prefs.CloseToTray;
            hint.Text = portable ? "Windows startup is unavailable in portable mode."
                : scheduled ? "Your sign-in backup requires startup. Change the schedule to turn it off."
                : "Changes are saved immediately. Right-click the tray icon and choose Exit to quit.";
        };
        RoutedEventHandler save = (sender, e) =>
        {
            var old = prefs;
            try
            {
                prefs = Json().Deserialize<Options>(Json().Serialize(old));
                if (sender == startup) prefs.StartWithWindows = startup.IsChecked == true;
                if (sender == hidden) prefs.StartHidden = hidden.IsChecked == true;
                prefs.Tray = minimize.IsChecked == true;
                prefs.CloseToTray = close.IsChecked == true;
                SaveOptions();
                if (sender == startup)
                {
                    try { register(prefs.StartWithWindows); }
                    catch { prefs = old; SaveOptions(); throw; }
                }
            }
            catch (Exception ex) { prefs = old; MessageBox.Show(owner, ex.Message, "Savepunkt"); }
            refresh();
        };
        startup.Click += save; hidden.Click += save; minimize.Click += save; close.Click += save;
        refresh();
        return refresh;
    }
    static Window SettingsWindow()
    {
        var d = (Window)ReadWindow("Settings"); DialogTheme(d); BindStorage(d); BindDonation(d);
        d.Height = Math.Min(d.Height, SystemParameters.WorkArea.Height);
        var refreshDesktop = BindDesktopOptions(d, LoginOption);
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
        var summary = (TextBlock)d.FindName("BackupSummary");
        Action refreshBackup = () => {
            var count = Patterns(prefs.Exclude).Length;
            string schedule = prefs.Frequency == "Off" ? "Schedule off" : prefs.Frequency;
            if (schedule == "Weekly") schedule += " on " + (DayOfWeek)prefs.Weekday;
            if (prefs.Frequency == "Daily" || prefs.Frequency == "Weekly") schedule += " at " + prefs.Time;
            summary.Text = (prefs.Smart ? "Smart Backup" : "Full copies") + "  ·  " +
                count + (count == 1 ? " exclusion" : " exclusions") + "  ·  " + schedule;
        };
        refreshBackup();
        ((Button)d.FindName("BackupPreferences")).Click += (s, e) => { Preferences(d); refreshDesktop(); refreshBackup(); };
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
