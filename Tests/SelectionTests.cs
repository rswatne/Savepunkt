using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

partial class Savepunkt
{
    static void CheckSelectionTotal()
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        int ticks = 0;
        timer.Tick += (s,e) => { if (sizing == null || ++ticks >= 250) frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
        timer.Stop();
        Require(sizing == null && Get<TextBlock>("SelectedSize").Text == SizeText(Prepare(Selected()).Total), "Selection bytes match preview");
    }

    static void CheckWheel()
    {
        var file = new TextBlock { Height = 40 };
        var viewer = new FileListViewer { Height = 80, Content = file };
        var panel = new StackPanel();
        panel.Children.Add(viewer);
        int forwarded = 0;
        panel.MouseWheel += (s,e) => { forwarded++; e.Handled = true; };
        Action layout = () => {
            panel.Measure(new Size(300,200));
            panel.Arrange(new Rect(0,0,300,200));
            panel.UpdateLayout();
        };
        Action<int> wheel = delta => file.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = Mouse.MouseWheelEvent });
        layout();
        wheel(-120);
        Require(forwarded == 1, "Short file list forwards wheel");
        file.Height = 800;
        layout();
        wheel(120);
        wheel(-120);
        Require(forwarded == 2 && viewer.ScrollableHeight > 0, "Long file list scrolls internally except at top");
        viewer.ScrollToBottom();
        layout();
        wheel(-120);
        Require(forwarded == 3, "Bottom forwards wheel");
    }
}
