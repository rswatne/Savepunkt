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
    static bool Preferences(Window owner)
    {
        bool changed = false;
        StackPanel b, a; var d = Sheet("Backup options", out b, out a); d.Owner = owner; d.Height = Math.Min(730, SystemParameters.WorkArea.Height);
        Note(b, "Copy settings", true);
        var smart = Field(b, "Smart Backup   ·   NTFS only", prefs.Smart);
        Note(b, "Reuse identical files from the latest backup using hard links. Editing shared backup files changes every linked copy. Keep a separate independent backup. Other drives use full copies.");
        Note(b, "Exclude file and folder names   ·   separate with semicolons", true);
        var exclusions = new TextBox { Text = prefs.Exclude, Padding = new Thickness(8), TextWrapping = TextWrapping.Wrap }; b.Children.Add(exclusions);
        Note(b, "Examples: *.tmp; cache; Logs\\*.log. Applies to every profile. Check Preview before backing up.");
        Note(b, "Schedule", true);
        var plan = Note(b, ScheduleSummary(prefs));
        Act(b, "Edit schedule", () => { if (EditSchedule(d)) { changed = true; plan.Text = ScheduleSummary(prefs); } });
        Act(a, "Cancel", d.Close);
        Act(a, "Save options", () =>
        {
            Patterns(exclusions.Text);
            var previous = prefs;
            prefs = Json().Deserialize<Options>(Json().Serialize(previous));
            prefs.Smart = smart.IsChecked == true; prefs.Exclude = exclusions.Text;
            try
            {
                // Keep an active selection schedule valid when only these settings change.
                if (!prefs.ByProfile && prefs.Frequency != "Off" && SelectionId(previous.Exclude, previous.Smart) == previous.Selection)
                    prefs.Selection = SelectionId(prefs.Exclude, prefs.Smart);
                SaveOptions();
            }
            catch { prefs = previous; SaveOptions(); throw; }
            if (previous.Exclude != prefs.Exclude) RefreshSelectionSize(Selected());
            d.DialogResult = true;
        }, true); return d.ShowDialog() == true || changed;
    }

}
