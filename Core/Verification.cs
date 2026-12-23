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
    static List<string> VerifyBackup(string root, Job job)
    {
        var map = Index(root); if (map.Count == 0) throw new IOException("Empty backup index.");
        var result = new List<string>(); int n = 0;
        foreach (var pair in map)
        {
            job.Check(); job.Current = (++n) + " / " + map.Count + "   " + pair.Key;
            try { using (var input = File.OpenRead(SafePayload(root, pair.Key))) if (job.Digest(input, false) != pair.Value) result.Add("Changed   " + pair.Key); }
            catch (OperationCanceledException) { throw; }
            catch (Exception e) { result.Add("Missing or unreadable   " + pair.Key + "   " + e.Message); }
        }
        result.Insert(0, (map.Count - result.Count) + " of " + map.Count + " indexed files verified   ·   " + result.Count + " issues");
        return result;
    }
    static List<string> CompareBackups(string first, string second)
    {
        return CompareIndexes(Index(first), Index(second));
    }
    static List<string> CompareIndexes(Dictionary<string, string> before, Dictionary<string, string> after)
    {
        var result = new List<string>(); int added = 0, removed = 0, changed = 0;
        foreach (var key in before.Keys.Union(after.Keys, CI).OrderBy(k => k, CI))
        {
            if (!before.ContainsKey(key)) { added++; result.Add("Added    " + key); }
            else if (!after.ContainsKey(key)) { removed++; result.Add("Removed    " + key); }
            else if (before[key] != after[key]) { changed++; result.Add("Changed    " + key); }
        }
        result.Insert(0, added + " added   ·   " + changed + " changed   ·   " + removed + " removed");
        return result;
    }
}
