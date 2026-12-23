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
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
    static int captionResult = -1; static bool night;
    static readonly string themeFile = "appearance.txt";
    static bool ReadTheme()
    {
        try { return File.ReadAllText(Path.Combine(store, themeFile)).Trim() == "dark"; } catch { return false; }
    }
    static ResourceDictionary lightBrushes, darkBrushes;
    static ResourceDictionary Colors()
    {
        if (night) return darkBrushes ?? (darkBrushes = (ResourceDictionary)XamlReader.Parse(Resource("Dark.xaml")));
        return lightBrushes ?? (lightBrushes = (ResourceDictionary)XamlReader.Parse(Resource("Light.xaml")));
    }
    static System.Windows.Media.SolidColorBrush Paint(string hex)
    {
        var brush = Colors()["tone" + hex] as System.Windows.Media.SolidColorBrush;
        if (brush == null) brush = (System.Windows.Media.SolidColorBrush)new System.Windows.Media.BrushConverter().ConvertFromString("#" + hex);
        if (!brush.IsFrozen) brush.Freeze();
        return brush;
    }
    static void Palette(Window window)
    {
        foreach (string key in Colors().Keys)
        {
            var code = key.Substring(4); var brush = Paint(code);
            window.Resources[key] = brush; window.Resources["color" + code] = brush.Color;
        }
    }
    static void SwitchTheme(bool darkMode, bool save)
    {
        night = darkMode; Palette(w); Caption(w);
        if (save) try { WriteLocal(themeFile, night ? "dark" : "light"); } catch (Exception ex) { Say("Could not save appearance. " + ex.Message); }
    }
    static void InitTheme()
    {
        var toggle = Get<System.Windows.Controls.Primitives.ToggleButton>("Night");
        toggle.IsChecked = night;
        toggle.Click += (s, e) => SwitchTheme(toggle.IsChecked == true, true);
    }
    static void Caption(Window window)
    {
        try
        {
            var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;
            int dark = night ? 1 : 0, frame = night ? 0x2E1B18 : 0xFCE7DC, ink = night ? 0xFFF3F3 : 0x3F2419, corner = 2, edge = night ? 0x554337 : 0xE6CDBE;
            DwmSetWindowAttribute(handle, 20, ref dark, 4);
            DwmSetWindowAttribute(handle, 33, ref corner, 4);
            DwmSetWindowAttribute(handle, 34, ref edge, 4);
            int result = DwmSetWindowAttribute(handle, 35, ref frame, 4); captionResult = result;
            DwmSetWindowAttribute(handle, 36, ref ink, 4);
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }
    static void Theme(Window window)
    {
        Palette(window); window.SourceInitialized += (s, e) => Caption(window);
        using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location)) window.Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
        var area = SystemParameters.WorkArea;
        if (area.Width > 0 && area.Height > 0)
        {
            window.MinWidth = Math.Min(area.Width, window.MinWidth);
            window.MinHeight = Math.Min(area.Height, window.MinHeight);
            window.Width = Math.Min(window.Width, area.Width);
            window.Height = Math.Min(window.Height, area.Height);
        }
    }
    static void DialogTheme(Window dialog)
    {
        Theme(dialog);
        dialog.Background = Paint("DCE7FC");
        dialog.Resources[typeof(Button)] = w.Resources[typeof(Button)]; dialog.Resources[typeof(CheckBox)] = w.Resources["SmallCheck"]; dialog.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = w.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)];
        foreach (var name in new[] { "Go", "Accept", "Inventory" })
        {
            var button = dialog.FindName(name) as Button;
            if (button != null) button.Foreground = Paint("19243F");
        }
    }
}