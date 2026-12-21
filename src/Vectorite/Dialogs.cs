using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Vectorite.Core;

namespace Vectorite;

internal static class Dialogs
{
    private static Window Frame(Window owner, string title, UIElement body, Func<bool> accept)
    {
        var window = new Window
        {
            Title = title, Owner = owner, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false
        };
        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 80 };
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80 };
        ok.Click += (_, _) => { if (accept()) window.DialogResult = true; else MessageBox.Show(window, "Enter sizes between 1 and 10000."); };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(ok); buttons.Children.Add(cancel);
        var panel = new StackPanel { Margin = new Thickness(14), MinWidth = 260 };
        panel.Children.Add(body); panel.Children.Add(buttons);
        window.Content = panel;
        return window;
    }

    private static StackPanel Row(string label, UIElement field)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock { Text = label, Width = 60, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(field);
        return row;
    }

    private static bool Size(string text, out int value) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out value) && value is >= 1 and <= 10000;

    /// <summary>Asks for a pixel size. <paramref name="option"/> adds a tick box.</summary>
    public static (int W, int H, bool Option)? AskSize(Window owner, string title, float width, float height, string option, bool optionValue)
    {
        var w = new TextBox { Width = 90, Text = Math.Round(width).ToString(CultureInfo.CurrentCulture) };
        var h = new TextBox { Width = 90, Text = Math.Round(height).ToString(CultureInfo.CurrentCulture) };
        var lockRatio = new CheckBox { Content = "Keep proportions", IsChecked = true, Margin = new Thickness(60, 4, 0, 4) };
        var check = new CheckBox { Content = option, IsChecked = optionValue, Margin = new Thickness(60, 4, 0, 0) };
        float ratio = width / height;
        bool busy = false;
        void Follow(TextBox from, TextBox to, float k)
        {
            if (busy || lockRatio.IsChecked != true || !Size(from.Text, out var v)) return;
            busy = true; to.Text = Math.Max(1, (int)Math.Round(v * k)).ToString(CultureInfo.CurrentCulture); busy = false;
        }
        w.TextChanged += (_, _) => Follow(w, h, 1 / ratio);
        h.TextChanged += (_, _) => Follow(h, w, ratio);

        var presets = new WrapPanel { MaxWidth = 300, Margin = new Thickness(0, 0, 0, 8) };
        foreach (var (name, pw, ph) in new[] { ("64", 64, 64), ("128", 128, 128), ("256", 256, 256), ("512", 512, 512), ("1024", 1024, 1024), ("Logo 1200×400", 1200, 400), ("Banner 1920×1080", 1920, 1080) })
        {
            var b = new Button { Content = name };
            b.Click += (_, _) => { busy = true; lockRatio.IsChecked = false; w.Text = pw.ToString(); h.Text = ph.ToString(); ratio = (float)pw / ph; busy = false; };
            presets.Children.Add(b);
        }

        var body = new StackPanel();
        body.Children.Add(presets);
        body.Children.Add(Row("Width", w)); body.Children.Add(Row("Height", h));
        body.Children.Add(lockRatio); body.Children.Add(check);
        int rw = 0, rh = 0;
        var window = Frame(owner, title, body, () => Size(w.Text, out rw) && Size(h.Text, out rh));
        return window.ShowDialog() == true ? (rw, rh, check.IsChecked == true) : null;
    }

    public static List<int>? AskIconSizes(Window owner)
    {
        var body = new StackPanel();
        body.Children.Add(new TextBlock { Text = "Sizes to include in the .ico:", Margin = new Thickness(0, 0, 0, 6) });
        var boxes = Raster.IconSizes.Select(s => new CheckBox { Content = $"{s} × {s}", IsChecked = s is 16 or 24 or 32 or 48 or 64 or 128 or 256, Tag = s }).ToList();
        boxes.ForEach(b => body.Children.Add(b));
        var window = Frame(owner, "Export icon", body, () => boxes.Any(b => b.IsChecked == true));
        return window.ShowDialog() == true ? boxes.Where(b => b.IsChecked == true).Select(b => (int)b.Tag).ToList() : null;
    }
}
