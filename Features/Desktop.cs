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
    static F.NotifyIcon tray;
    static void ShowMain() { w.Show(); w.WindowState = WindowState.Normal; w.Activate(); if (tray != null) tray.Visible = false; }
    static void Desktop(string[] args)
    {
        ReadOptions(); ReadRules(); atLogin = args.Contains("--scheduled"); if (portable) prefs.Frequency = "Off";
        tray = new F.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location), Text = "Savepunkt " + AppVersion };
        var menu = new F.ContextMenuStrip();
        menu.Items.Add("Open Savepunkt", null, (s, e) => ShowMain());
        menu.Items.Add("Preview backup", null, (s, e) => { ShowMain(); if (!occupied && Get<Grid>("Main").IsEnabled) Preview(); });
        menu.Items.Add("Exit", null, (s, e) => { if (!occupied) w.Close(); else ShowMain(); });
        tray.ContextMenuStrip = menu; tray.DoubleClick += (s, e) => ShowMain();
        w.StateChanged += (s, e) => { if (prefs.Tray && w.WindowState == WindowState.Minimized) { tray.Visible = true; w.Hide(); } };
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        timer.Tick += (s, e) => Scheduled();
        var gameTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        gameTimer.Tick += (s, e) => WatchGames(); gameTimer.Start();
        Get<Button>("DismissUpdate").Click += (s, e) => Get<Border>("UpdateNotice").Visibility = Visibility.Collapsed;
        Get<Button>("ViewRelease").Click += (s, e) => InstallUpdate(w, (Version)Get<Button>("ViewRelease").Tag);
        bool started = false;
        w.ContentRendered += async (s, e) =>
        {
            if (started) return;
            started = true;
            timer.Start();
            Scheduled();
            if (prefs.Updates)
            {
                var next = await CheckRelease();
                if (prefs.Updates) ShowUpdate(next);
            }
        };
        w.Closed += (s, e) => { gameTimer.Stop(); timer.Stop(); tray.Visible = false; tray.Dispose(); menu.Dispose(); };
    }
}
