using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

partial class Savepunkt
{
    static Window FindGamesWindow(string[] quick, string[] deep)
    {
        StackPanel body, footer;
        var view = Sheet("Find games", out body, out footer);
        view.Height = Math.Min(685, SystemParameters.WorkArea.Height);
        Note(body, "Both scans check the built-in game database. Review matches in Backup before selecting them.");
        var scans = new UniformGrid { Columns = 2 };
        body.Children.Add(scans);
        Action<Action> choose = action => { view.Close(); w.Dispatcher.BeginInvoke(action); };

        var first = Card(scans);
        Act(first, "Quick scan", () => choose(() => Run(quick, true)), true);
        Note(first, "Start here for common save locations.");
        var second = Card(scans);
        Act(second, "Deep scan", () => choose(() => Run(deep, true)));
        Note(second, "Include AppData and Documents.");

        Note(body, "Other ways to find saves", true);
        var options = new UniformGrid { Columns = 2 };
        body.Children.Add(options);
        var installed = Card(options);
        Act(installed, "Installed games", () => choose(() => Games(null)));
        Note(installed, "Steam, Epic, GOG and Xbox.");
        var folder = Card(options);
        Act(folder, "Scan game folder", () =>
        {
            var path = Pick();
            if (path == null) return;
            if (path.Length <= 3) throw new IOException("Choose a subfolder.");
            choose(() => Run(new[] { path }, false));
        });
        Note(folder, "Search only the folder you choose.");
        var alternate = Card(options);
        Act(alternate, "Cracked Games", () => choose(SpecialSaves));
        Note(alternate, "Check alternate save locations.");
        var detector = Card(options);
        Act(detector, "Save Detector", () => choose(Monitor));
        Note(detector, "Watch files while you play.");
        Act(footer, "Close", view.Close);
        return view;
    }

    static string[] ScanMatches(string[] roots, List<string> errors, bool includeDatabase)
    {
        var found = Find(roots, errors);
        if (!includeDatabase) return found;
        var matches = new HashSet<string>(found, CI);
        foreach (var path in titles.Keys)
        {
            if (path.IndexOf('\\') < 0 || !Directory.Exists(path)) continue;
            try
            {
                if (LinkedParent(path)) errors.Add(path);
                else matches.Add(path);
            }
            catch (Exception ex) { errors.Add(path + " " + ex.Message); }
        }
        return matches.OrderByDescending(x => known.ContainsKey(x)).ThenBy(Label, CI).ThenBy(x => x, CI).ToArray();
    }
}
