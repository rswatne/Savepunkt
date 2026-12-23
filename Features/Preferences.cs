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
    static CheckBox Field(Panel b, string label, bool value)
    {
        var c = new CheckBox { Content = label, IsChecked = value, Foreground = Paint("19243F"), Margin = new Thickness(4, 8, 0, 8) };
        b.Children.Add(c); return c;
    }
    static ComboBox Choice(Panel b, string[] items, string current)
    {
        var box = new ComboBox { ItemsSource = items, SelectedItem = current, Padding = new Thickness(8), Margin = new Thickness(2, 5, 2, 6) };
        b.Children.Add(box); return box;
    }
    static void Preferences(Window owner)
    {
        StackPanel b, a; var d = Sheet("Backup options", out b, out a); d.Owner = owner; d.Height = Math.Min(730, SystemParameters.WorkArea.Height);
        Note(b, "Copy settings", true);
        var smart = Field(b, "Smart Backup   ·   NTFS only", prefs.Smart);
        Note(b, "Reuse identical files from the latest backup using hard links. Editing shared backup files changes every linked copy. Keep a separate independent backup. Other drives use full copies.");
        Note(b, "Exclude file and folder names   ·   separate with semicolons", true);
        var exclusions = new TextBox { Text = prefs.Exclude, Padding = new Thickness(8), TextWrapping = TextWrapping.Wrap }; b.Children.Add(exclusions);
        Note(b, "Examples: *.tmp; cache; Logs\\*.log. Applies to every profile. Check Preview before backing up.");
        Note(b, "Schedule   ·   current selection and destination", true);
        var frequency = Choice(b, portable ? new[] { "Off", "Daily", "Weekly" } : new[] { "Off", "Daily", "Weekly", "At sign-in" }, prefs.Frequency);
        var day = Choice(b, Enum.GetNames(typeof(DayOfWeek)), ((DayOfWeek)prefs.Weekday).ToString());
        var hour = new TextBox { Text = prefs.Time, Padding = new Thickness(8) }; b.Children.Add(hour);
        var hint = Note(b, "");
        Action refresh = () =>
        {
            string f = frequency.SelectedItem as string;
            day.Visibility = f == "Weekly" ? Visibility.Visible : Visibility.Collapsed;
            hour.Visibility = f == "Daily" || f == "Weekly" ? Visibility.Visible : Visibility.Collapsed;
            hint.Text = f == "At sign-in" ? "Starts this EXE at Windows sign-in and backs up without preview. Keep the EXE in place." : f == "Off" ? "No scheduled backups. Profile rules are separate." : "Local time (HH:mm). Leave Savepunkt running, including in the tray. Missed times run later the same day.";
        };
        frequency.SelectionChanged += (s, e) => refresh(); refresh();
        if (portable) Note(b, "Portable schedules must be enabled again after restarting."); Note(b, "Desktop", true);
        var minimize = Field(b, "Minimize to the system tray", prefs.Tray);
        var close = Field(b, "Close to the system tray when I click X", prefs.CloseToTray);
        var startup = Field(b, "Start Savepunkt when I sign in to Windows", !portable && prefs.StartWithWindows);
        var hidden = Field(b, "Start in the system tray at Windows sign-in", !portable && prefs.StartHidden);
        startup.IsEnabled = hidden.IsEnabled = !portable;
        Note(b, portable ? "Windows startup is unavailable in portable mode." : "At sign-in backups also start Savepunkt. Right-click the tray icon and choose Exit to quit.");
        var updates = Field(b, "Check GitHub for new releases on startup", prefs.Updates);
        Note(b, "Checks GitHub for new versions. Updates are never installed automatically.");
        Act(a, "Cancel", d.Close);
        Act(a, "Save options", () =>
        {
            var f = frequency.SelectedItem as string ?? "Off"; TimeSpan when;
            if ((f == "Daily" || f == "Weekly") && !TimeSpan.TryParseExact(hour.Text, @"hh\:mm", null, out when)) throw new Exception("Use 24-hour time, for example 18:30.");
            Patterns(exclusions.Text);
            if (f != "Off")
            {
                if (Selected().Length == 0 || !Directory.Exists(dest)) throw new Exception("Select sources and an available destination first.");
                if (MessageBox.Show(d, "Allow unattended backups of " + Selected().Length + " selected sources to\n" + dest + "\n\n" + hint.Text + "\nReview your selection in Preview first. Continue?", "Confirm schedule", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            }
            var previous = prefs;
            prefs = new Options { Smart = smart.IsChecked == true, Tray = minimize.IsChecked == true,
                CloseToTray = close.IsChecked == true, StartWithWindows = startup.IsChecked == true,
                StartHidden = hidden.IsChecked == true, Updates = updates.IsChecked == true, Exclude = exclusions.Text, Time = hour.Text, Weekday = day.SelectedIndex, Frequency = f, Last = previous.Last, Keep = previous.Keep };
            try
            {
                prefs.Selection = SelectionId(prefs.Exclude, prefs.Smart);
                if (f != "Off") SaveProfile(activeName, "session.json");
                SaveOptions();
                if (previous.StartWithWindows || prefs.StartWithWindows || previous.Frequency == "At sign-in" || f == "At sign-in") LoginOption(prefs.StartWithWindows || f == "At sign-in");
            }
            catch { prefs = previous; SaveOptions(); throw; }
            if (previous.Exclude != prefs.Exclude) RefreshSelectionSize(Selected());
            scheduleStatus = ""; d.DialogResult = true;
        }, true); d.ShowDialog();
    }

}
