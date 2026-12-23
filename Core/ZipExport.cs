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
    static readonly string[] Meta = { "Savepunkt.tsv", "Folders.tsv", "Report.txt", "Applications.txt", "Rapport.txt", StampFile };
    static List<string> Pack(string folder, string output, Job job)
    {
        if (Under(output, folder) || LinkedParent(Path.GetDirectoryName(output))) throw new IOException("Save the ZIP outside the backup, without links.");
        var map = Index(folder); if (map.Count == 0) throw new IOException("Empty backup index.");
        string temp = output + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".part";
        bool owned = false;
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                owned = true;
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                {
                    foreach (var key in map.Keys.Concat(Meta.Where(x => File.Exists(Path.Combine(folder, x)))))
                    {
                        job.Check(); job.Current = "Compressing   " + key;
                        using (var source = File.OpenRead(SafePayload(folder, key)))
                        using (var entry = zip.CreateEntry(key.Replace('\\', '/'), CompressionLevel.Optimal).Open()) job.Transfer(source, entry);
                    }
                }
                stream.Position = 0;
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, true))
                {
                    foreach (var item in map)
                    {
                        job.Check(); job.Current = "Verifying ZIP   " + item.Key;
                        using (var data = zip.GetEntry(item.Key.Replace('\\', '/')).Open()) if (job.Digest(data, false) != item.Value) throw new IOException("Checksum mismatch: " + item.Key);
                    }
                }
            }
            job.Check(); File.Move(temp, output); owned = false;
            return new List<string> { "ZIP verified   ·   " + SizeText(new FileInfo(output).Length), output, "Extract the ZIP before restoring." };
        }
        finally { if (owned) File.Delete(temp); }
    }
}
