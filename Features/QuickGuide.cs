using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class Savepunkt
{
    const string HelpProfile = "A profile remembers what to back up and where. Protection status, schedules, Live Backup and notices about connected drives only work for saved profiles.";

    // A small question mark. Hover or click to read the explanation.
    static Button Help(Panel panel, string text)
    {
        var mark = new Button { Margin = new Thickness(4, 0, 4, 0) }; SetHelp(mark, text); panel.Children.Add(mark); return mark;
    }
    static void SetHelp(Button mark, string text)
    {
        mark.Content = "?"; mark.Width = mark.Height = 22; mark.Padding = new Thickness(0); mark.FontSize = 12; mark.VerticalAlignment = VerticalAlignment.Center; mark.Cursor = System.Windows.Input.Cursors.Help;
        System.Windows.Automation.AutomationProperties.SetName(mark, "Help"); System.Windows.Automation.AutomationProperties.SetHelpText(mark, text);
        var words = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 320, FontSize = 13 };
        var tip = new ToolTip { Content = words, Padding = new Thickness(12, 9, 12, 9), PlacementTarget = mark, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        // Set on opening, so it follows a theme change.
        tip.Opened += (s, e) => { tip.Background = Paint("F4F7FF"); tip.BorderBrush = Paint("76819D"); words.Foreground = Paint("19243F"); };
        mark.ToolTip = tip; ToolTipService.SetInitialShowDelay(mark, 150); ToolTipService.SetShowDuration(mark, 60000);
        mark.Click += (s, e) => tip.IsOpen = true;
        mark.MouseLeave += (s, e) => tip.IsOpen = false; mark.LostKeyboardFocus += (s, e) => tip.IsOpen = false;
    }
    static TextBlock Title(Panel panel, string text, string help)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal }; panel.Children.Add(row);
        var title = Note(row, text, true); Help(row, help); return title;
    }
    static void SetupHelp()
    {
        SetHelp(Get<Button>("HelpTarget"), "The folder where copies are stored. Use another drive than the files themselves, for example a USB drive. Every backup gets its own dated folder.");
        var small = Get<Button>("HelpTarget"); small.Width = small.Height = 18; small.FontSize = 11; small.Margin = new Thickness(7, -2, 0, -2);
        SetHelp(Get<Button>("HelpSources"), "Tick the folders or files to copy. Choose Show to pick single files. Listed folders without a tick are not copied.");
        SetHelp(Get<Button>("HelpRun"), "Back up copies the ticked sources once. To keep them protected over time, save the selection under My profiles. Quick guide shows each step.");
        Get<Button>("Guide").Click += (s, e) => GuideWindow().ShowDialog();
    }
    // The first saved profile that can be backed up.
    static KeyValuePair<string, Profile>? ReadyProfile(bool withoutBackup = false)
    {
        foreach (var file in Saved())
            try
            {
                var p = ReadProfile(file);
                if (string.IsNullOrEmpty(p.Target) || NothingSelected(p) || (withoutBackup && HasBackup(file))) continue;
                return new KeyValuePair<string, Profile>(file, p);
            }
            catch (Exception ex) { if (ex is OutOfMemoryException) throw; }
        return null;
    }
    static bool HasBackup(string file) { return ResultsFor(file).Destinations.Any(x => x.Success != null); }
    // Fills an empty profile with the same name instead of adding a second one.
    static void SaveNamed(string name)
    {
        var p = CurrentProfile(name); string file = null;
        foreach (var saved in Saved())
            try { var old = ReadProfile(saved); if (CI.Equals(old.Name, name) && NothingSelected(old)) { file = saved; p.Favorite = old.Favorite; p.CoverFile = old.CoverFile; break; } }
            catch (Exception ex) { if (ex is OutOfMemoryException) throw; }
        if (file == null) StoreProfile(p); else { ForgetRule(file); StoreProfile(p, file); }
        activeName = name; Remember(); Say("Profile saved · " + name);
    }
    static bool FirstStart() { return !testing && !prefs.GuideShown && Saved().Length == 0; }
    static void ShowFirstGuide()
    {
        if (!FirstStart() || !w.IsVisible || !CanWatch()) return;
        prefs.GuideShown = true; try { SaveOptions(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        GuideWindow().ShowDialog();
    }
    static Window GuideWindow()
    {
        StackPanel b, a; var d = Sheet("Quick guide", out b, out a); d.Width = 640; d.Height = Math.Min(760, SystemParameters.WorkArea.Height);
        var host = new StackPanel(); b.Children.Add(host); Action refresh = null;
        refresh = () => { host.Children.Clear(); GuideSteps(d, host, refresh); };
        refresh(); Act(a, "Close", d.Close); return d;
    }
    static void GuideSteps(Window d, Panel host, Action refresh)
    {
        var ready = ReadyProfile(); bool saved = ready != null, chosen = saved || !NothingSelected(CurrentProfile("Current")), target = saved || (dest != null && Directory.Exists(dest));
        bool copied = Saved().Any(HasBackup) && saved && ReadyProfile(true) == null;
        int next = !chosen ? 1 : !target ? 2 : !saved ? 3 : !copied ? 4 : 5;
        Note(host, next == 5 ? "You are set up. Your profile has a backup." : "Four steps to your first protected backup. Finished steps are ticked.");
        var actions = Step(host, 1, "Choose what to back up", "Tick folders or files on the Backup page, or let Savepunkt look for game saves.", chosen, next);
        Act(actions, "Find games", () => { d.Close(); Raise("FindGames"); }, next == 1);
        Act(actions, "Go to the list", () => { d.Close(); Say("Tick what to back up. Then open Quick guide again."); });
        actions = Step(host, 2, "Choose where to store copies", target ? "Copies go to " + (saved ? ready.Value.Value.Target : dest) + "." : "Another drive is safest, for example a USB drive.", target, next);
        Act(actions, "Choose destination", () => { Raise("Target"); refresh(); }, next == 2);
        actions = Step(host, 3, "Save it as a profile", "The profile remembers your choices, so Savepunkt can check and update them later.", saved, next);
        if (next == 3)
        {
            var name = new TextBox { Text = activeName == "Last selection" ? "My backup" : activeName, Width = 220, MaxLength = 64, Padding = new Thickness(8), Margin = new Thickness(3, 4, 5, 4), Background = Paint("F4F7FF"), Foreground = Paint("19243F"), CaretBrush = Paint("19243F") };
            System.Windows.Automation.AutomationProperties.SetName(name, "Profile name"); actions.Children.Add(name);
            Act(actions, "Save profile", () => { if (name.Text.Trim() == "") throw new Exception("Enter a profile name."); SaveNamed(name.Text.Trim()); refresh(); }, true);
        }
        actions = Step(host, 4, "Make the first backup", "Savepunkt copies the files and checks every copy.", copied, next);
        if (next == 4) Act(actions, "Back up now", () => { var first = ReadyProfile(true); if (first != null && BackUpProfile(d, first.Value.Key, first.Value.Value)) refresh(); }, true);
        Title(host, "Keep it protected", HelpProfile);
        Note(host, "Dashboard shows whether your profiles are up to date. A schedule makes copies for you. When a backup drive is connected, Savepunkt asks to update changed profiles.");
        var more = new WrapPanel(); host.Children.Add(more);
        Act(more, "Open Dashboard", () => { d.Close(); Dashboard(); }, next == 5);
        Act(more, "Set a schedule", () => { EditSchedule(d); });
        Act(more, "Backup drives", () => { var drives = DrivesWindow(); drives.Owner = d; drives.ShowDialog(); });
        Note(host, "Open this guide again from the sidebar. Hover over a question mark to read more.");
    }
    static WrapPanel Step(Panel host, int number, string title, string text, bool done, int next)
    {
        var card = Card(host); var row = new DockPanel(); card.Children.Add(row);
        var circle = new Border
        {
            Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 3, 12, 0), VerticalAlignment = VerticalAlignment.Top,
            Background = Paint(done || number == next ? "5F50D4" : "76819D"),
            Child = new TextBlock { Text = done ? "✓" : number.ToString(), Foreground = System.Windows.Media.Brushes.White, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };
        System.Windows.Automation.AutomationProperties.SetName(circle, done ? "Done" : "Step " + number); row.Children.Add(circle);
        var words = new StackPanel(); row.Children.Add(words);
        Note(words, title).FontWeight = FontWeights.SemiBold; Note(words, text);
        var actions = new WrapPanel(); words.Children.Add(actions); return actions;
    }
    static void Raise(string button) { Get<Button>(button).RaiseEvent(new RoutedEventArgs(Button.ClickEvent, Get<Button>(button))); }
}
