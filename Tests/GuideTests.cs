using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Controls;

partial class Savepunkt
{
    static void GuideTests()
    {
        var previous = store; var prior = prefs; string name = activeName, target = dest; var oldRules = rulesByProfile;
        var root = Path.GetFullPath(@"work\guide-" + Guid.NewGuid().ToString("N").Substring(0, 6));
        string session = Path.Combine(root, "before.json"), source = Directory.CreateDirectory(Path.Combine(root, "Saves")).FullName, copies = Directory.CreateDirectory(Path.Combine(root, "copies")).FullName;
        try
        {
            store = Directory.CreateDirectory(Path.Combine(root, "data")).FullName; prefs = new Options(); rulesByProfile = new Dictionary<string, ExitRule>(CI);
            File.WriteAllText(session, Json().Serialize(CurrentProfile(name))); File.WriteAllText(Path.Combine(source, "slot.sav"), "data");
            picks.rules.Clear(); dest = null; activeName = "Last selection";
            Func<string[]> steps = () => Within<Border>(GuideWindow()).Select(x => x.Child as TextBlock).Where(x => x != null).Select(x => x.Text).Where(x => x == "✓" || x.Length == 1 && char.IsDigit(x[0])).ToArray();
            Func<string> state = () => string.Join("", steps());
            Require(state() == "1234", "Guide starts at step one");
            StoreProfile(CurrentProfile("Mine")); string empty = Saved().Single();
            Require(state() == "1234" && ReadyProfile() == null, "An empty profile does not finish the guide");
            Add(source, false); picks.Set(source, true); Require(state() == "✓234", "Guide sees the selection");
            dest = copies; Require(state() == "✓✓34", "Guide sees the destination");
            SaveNamed("Mine"); Require(Saved().Single() == empty && !NothingSelected(ReadProfile(empty)) && state() == "✓✓✓4", "Guide fills an empty profile with the same name");
            var p = ReadProfile(empty); ProfileBackup(empty, p, new Scope(p).Scan(), new Job());
            Require(state() == "✓✓✓✓" && ReadyProfile(true) == null, "Guide is finished after the first backup");
            SaveNamed("Mine"); Require(Saved().Length == 2, "A profile with a selection is never replaced");
            Require(Saved().Length > 0 && !FirstStart(), "Guide does not open by itself for existing profiles");
            var marks = new[] { "HelpTarget", "HelpSources", "HelpRun" }.Select(x => Get<Button>(x)).ToArray();
            Require(marks.All(x => (string)x.Content == "?" && x.ToolTip is ToolTip && System.Windows.Automation.AutomationProperties.GetHelpText(x).Length > 20), "Help marks explain the Backup page");
            prefs.GuideShown = true; SaveOptions(); prefs = new Options(); ReadOptions(); Require(prefs.GuideShown, "Remember that the guide was shown");
        }
        finally
        {
            ApplyProfile(session); store = previous; prefs = prior; activeName = name; dest = target; ShowTarget(); rulesByProfile = oldRules;
        }
    }
}
