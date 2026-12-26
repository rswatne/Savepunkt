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
    static string Resource(string key)
    {
        using (var r = new StreamReader(typeof(Savepunkt).Assembly.GetManifestResourceStream(key))) return r.ReadToEnd();
    }
    [STAThread]
    static void Main(string[] args)
    {
#if TESTS
        if(args.Length==1&&args[0]=="--fixture"){System.Threading.Thread.Sleep(1000);return;}
#endif
        var english = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = english;
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = english;
#if !TESTS && !DEMO && !CHECK
        if (TaskCommand(args)) return;
#endif
        try { StartStorage(); } catch (Exception ex) { MessageBox.Show(ex.Message, "Savepunkt"); return; }
#if !TESTS && !DEMO && !CHECK
        if (!StartInstance(args)) return;
#endif
        night = args.Length == 0 || args[0].StartsWith("--") ? ReadTheme() : args[0] == "dark"; w = (Window)ReadWindow("MainWindow"); if (portable) w.Title += "  ·  Portable"; Theme(w); InitTheme(); Setup();
#if DEMO
 Demo();new Detector().DemoView();
#else
#if CHECK
 if(args.Length==1&&args[0]=="scan"){var warnings=new List<string>();var configs=Discover(Folders(),warnings,true);Console.WriteLine("Profiles "+configs.Count+" errors "+warnings.Count+" inventory "+(Inventory().Length-4));foreach(var cfg in configs.Where(x=>!x.Category.StartsWith("Unknown")))Console.WriteLine(cfg.Title+" "+cfg.Files.Length);return;}
#endif
#if TESTS
 RunBackupTests();
#endif
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string[] roots = { home + "\\AppData\\Local", home + "\\AppData\\LocalLow", home + "\\AppData\\Roaming", docs + "\\My Games", home + "\\Saved Games", Environment.GetEnvironmentVariable("PUBLIC") + "\\Documents" };
        LoadDb(home, docs, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), roots[0]);
        Get<Button>("Apps").Click += (s, e) => ShowApps();
        Get<Button>("Reinstall").Click += (s, e) => Reinstall();
        Get<Button>("Recover").Click += (s, e) => Recover();
        Get<Button>("Settings").Click += (s, e) => { var d = SettingsWindow(); d.Owner = w; d.ShowDialog(); if (changingStore) w.Close(); };
        var fast = Locations(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), roots[5], Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) + @"\Steam\userdata");
        roots[2] = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        fast = WithVodka(fast, roots[2]);
        roots = fast.Concat(roots).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        Add(home + @"\Saved Games", false); Add(docs + @"\My Games", false);
        Get<Button>("Special").Click += (s, e) => SpecialSaves();
        Get<Button>("FindGames").Click += (s, e) => FindGamesWindow(fast, roots).ShowDialog();
        SetupSources();
        Get<Button>("Target").Click += (s, e) => { var p = Pick(); if (p != null) { dest = p; Get<TextBlock>("PathLabel").Text = p; } };
        Get<Button>("Start").Click += (s, e) => Preview();
        if (!testing && File.Exists(Path.Combine(store, "session.json"))) try { ApplyProfile(Path.Combine(store, "session.json")); } catch (Exception ex) { Say("Could not load your last selection. " + ex.Message); }
        w.Closing += (s, e) => { e.Cancel = !Get<Grid>("Main").IsEnabled; if (e.Cancel) CloseAfterDrive(); if (!e.Cancel && !testing && !changingStore && !background) Remember(); };
#if TESTS
 RunWindowTests();
#else
        background = args.Contains(RunArgument); Desktop(args); w.Closed += (s, e) => w.Dispatcher.BeginInvokeShutdown(System.Windows.Threading.DispatcherPriority.Background); if (background) w.Dispatcher.BeginInvoke(new Action(StartBackground)); else w.Show(); ListenForLaunch(); System.Windows.Threading.Dispatcher.Run();
        if (instance != null) instance.Dispose();
#endif
#endif
    }
    static readonly string AppVersion = typeof(Savepunkt).Assembly.GetName().Version.ToString(3);
    static Window ReadWindow(string name)
    {
        var markup = Resource(name + ".xaml").Replace("@VERSION@", AppVersion);
        if (name == "MainWindow") markup = markup.Replace("<!--SharedStyles-->", Resource("App.xaml"));
        return (Window)XamlReader.Parse(markup);
    }
}
