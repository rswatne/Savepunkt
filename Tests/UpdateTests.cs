using System;
using System.Diagnostics;
using System.IO;

partial class Savepunkt
{
    static void TestUpdater(string root)
    {
        var next = new Version("9.0.0");
        var name = UpdateAsset(next, false);
        Require(name == "Savepunkt-9.0.0.exe" && UpdateAsset(next, true) == "Savepunkt-9.0.0-Setup.exe", "Update assets");
        var manifest = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad  " + name + "\r\n";
        var bytes = System.Text.Encoding.ASCII.GetBytes("abc");
        using (var stream = new MemoryStream(bytes)) VerifyUpdate(stream, manifest, name);
        foreach (var invalid in new[] { "", manifest + manifest, manifest.Replace(name,"other.exe"), manifest.Replace("ba78","0000") })
        {
            bool blocked = false;
            try { using (var stream = new MemoryStream(bytes)) VerifyUpdate(stream, invalid, name); }
            catch (InvalidDataException) { blocked = true; }
            Require(blocked, "Reject missing, duplicate or invalid checksum");
        }
        var folder = Directory.CreateDirectory(Path.Combine(root, "Portable update")).FullName;
        var data = Directory.CreateDirectory(Path.Combine(folder, "Data")).FullName;
        File.WriteAllText(Path.Combine(data, marker), "keep");
        var current = Path.Combine(folder, "Savepunkt.exe");
        var staged = Path.Combine(folder, "next.exe");
        File.Copy(typeof(Savepunkt).Assembly.Location, current);
        File.WriteAllText(staged, "invalid");
        try { SwapUpdate(current, staged, x => { throw new InvalidOperationException(); }); }
        catch (InvalidOperationException) { }
        Require(File.ReadAllText(staged) == "invalid" && File.Exists(current), "Roll back failed launch");
        File.Copy(current, staged, true);
        Func<string,Process> start = path => Process.Start(new ProcessStartInfo(path, "--fixture") { UseShellExecute = false, CreateNoWindow = true });
        using (var original = start(current))
        {
            SwapUpdate(current, staged, file => {
                using (var child = start(file)) Require(child.WaitForExit(6000) && child.ExitCode == 0, "Restart updated fixture");
            });
            Require(original.WaitForExit(6000) && Directory.GetFiles(folder, "*.previous").Length == 1 &&
                File.ReadAllText(Path.Combine(data, marker)) == "keep", "Replace running executable and preserve portable data");
        }
    }
}
