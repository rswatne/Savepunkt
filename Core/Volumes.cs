using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

partial class Savepunkt
{
    sealed class Volume
    {
        public string Root, Id, Label;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool GetVolumeInformation(string root, StringBuilder label, int labelSize, out uint serial, out uint component, out uint flags, StringBuilder format, int formatSize);
    [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
    static extern int WNetGetConnection(string drive, StringBuilder remote, ref int size);

#if TESTS || DEMO
    static Dictionary<char, Volume> fakeVolumes;
#endif
    // The file system serial follows a drive between letters and PCs, and
    // changes when it is formatted. A mapped drive is identified by its share.
    // Returns null when the drive is missing or cannot be identified.
    static Volume VolumeAt(string path)
    {
#if TESTS || DEMO
        if (fakeVolumes != null && !string.IsNullOrEmpty(path))
        {
            Volume fake; if (fakeVolumes.TryGetValue(char.ToUpperInvariant(path[0]), out fake)) return Directory.Exists(fake.Root) ? fake : null;
        }
#endif
        try
        {
            if (string.IsNullOrEmpty(path) || path.Length < 3 || path[1] != ':' || path[2] != '\\') return null;
            var root = char.ToUpperInvariant(path[0]) + @":\";
            var drive = new DriveInfo(root);
            if (!drive.IsReady) return null;
            if (drive.DriveType == DriveType.Network)
            {
                int size = 1024; var remote = new StringBuilder(size);
                if (WNetGetConnection(root.Substring(0, 2), remote, ref size) != 0 || remote.Length == 0) return null;
                return new Volume { Root = root, Id = "share:" + remote.ToString().ToUpperInvariant(), Label = remote.ToString() };
            }
            var label = new StringBuilder(261); var format = new StringBuilder(261); uint serial, component, flags;
            if (!GetVolumeInformation(root, label, label.Capacity, out serial, out component, out flags, format, format.Capacity) || serial == 0) return null;
            return new Volume { Root = root, Id = "volume:" + format + "-" + serial.ToString("X8"), Label = label.ToString() };
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (ArgumentException) { return null; }
    }
    static List<Volume> Volumes()
    {
        return DriveInfo.GetDrives().Where(x => x.DriveType != DriveType.CDRom).Select(x => VolumeAt(x.Name)).Where(x => x != null).ToList();
    }
    // Finds a remembered folder after its drive letter changed. Returns null
    // when the drive is missing, or when cloned drives make the match unclear.
    static string LocateOn(string path, string id, IEnumerable<Volume> available)
    {
        if (string.IsNullOrEmpty(path) || path.Length < 3 || string.IsNullOrEmpty(id)) return null;
        var matches = available.Where(x => CI.Equals(x.Id, id)).ToArray();
        var same = matches.FirstOrDefault(x => char.ToUpperInvariant(x.Root[0]) == char.ToUpperInvariant(path[0]));
        if (same != null) return path;
        return matches.Length == 1 ? matches[0].Root + path.Substring(3) : null;
    }
}
