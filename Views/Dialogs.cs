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
    static Window Sheet(string title, out StackPanel body, out StackPanel actions)
    {
        var d = ReadWindow("Sheet");
        DialogTheme(d); d.Title = "Savepunkt  ·  " + title; ((TextBlock)d.FindName("Heading")).Text = title;
        body = (StackPanel)d.FindName("Body"); actions = (StackPanel)d.FindName("Actions"); if (w.IsVisible) d.Owner = w; return d;
    }
    static TextBlock Note(Panel panel, string text, bool strong = false)
    {
        var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = strong ? 17 : 14, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(2, 5, 6, 6) };
        panel.Children.Add(t); return t;
    }
    static Button Act(Panel panel, string title, Action action, bool primary = false)
    {
        var button = new Button { Content = title, Margin = new Thickness(3, 4, 3, 4), Padding = new Thickness(14, 9, 14, 9) };
        if (primary) { button.Background = Paint("5F50D4"); button.Foreground = System.Windows.Media.Brushes.White; }
        button.Click += (s, e) => { try { action(); } catch (Exception ex) { MessageBox.Show(ex.Message, "Savepunkt"); } };
        panel.Children.Add(button); return button;
    }
}
