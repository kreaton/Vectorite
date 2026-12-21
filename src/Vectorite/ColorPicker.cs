using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Vectorite.Core;
using SkiaSharp;

namespace Vectorite;

/// <summary>A colour swatch button with a drop-down: palette, hue/saturation/brightness/alpha and hex.</summary>
public sealed class ColorPicker : Button
{
    private static readonly string[] Swatches =
    {
        "#000000","#111827","#374151","#6B7280","#9CA3AF","#D1D5DB","#F3F4F6","#FFFFFF",
        "#DC2626","#EA580C","#F59E0B","#FACC15","#84CC16","#16A34A","#059669","#0D9488",
        "#0891B2","#0EA5E9","#2563EB","#4F46E5","#7C3AED","#C026D3","#DB2777","#E11D48"
    };

    private readonly Border _chip = new() { Width = 36, Height = 16, BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) };
    private readonly TextBlock _label = new() { Margin = new Thickness(6, 0, 0, 0), MinWidth = 70 };
    private readonly Popup _popup = new() { StaysOpen = false, AllowsTransparency = true };
    private readonly Slider[] _sliders = new Slider[4];
    private readonly TextBox _hex = new() { Width = 90 };
    private bool _loading;
    private string? _value;

    /// <summary>Raised when the user picks a colour (null = none).</summary>
    public event Action<string?>? Picked;
    public bool AllowNone { get; set; } = true;

    public string? Value
    {
        get => _value;
        set
        {
            _value = value;
            _chip.Background = value == null ? Brushes.Transparent : Brush(value);
            _label.Text = value ?? "None";
        }
    }

    public ColorPicker()
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(_chip);
        content.Children.Add(_label);
        Content = content;
        HorizontalContentAlignment = HorizontalAlignment.Left;
        Click += (_, _) => Open();
    }

    private static SolidColorBrush Brush(string hex)
    {
        var c = Colors.Parse(hex);
        return new SolidColorBrush(Color.FromArgb(c.Alpha, c.Red, c.Green, c.Blue));
    }

    private void Open()
    {
        var panel = new StackPanel { Width = 224 };
        var grid = new UniformGrid { Columns = 8 };
        foreach (var hex in Swatches)
        {
            var b = new Button { Background = Brush(hex), Height = 24, Margin = new Thickness(1), ToolTip = hex };
            b.Click += (_, _) => { Commit(hex); _popup.IsOpen = false; };
            grid.Children.Add(b);
        }
        panel.Children.Add(grid);
        string[] names = { "Hue", "Saturation", "Brightness", "Opacity" };
        for (int i = 0; i < 4; i++)
        {
            panel.Children.Add(new TextBlock { Text = names[i], Margin = new Thickness(2, 4, 0, 0) });
            _sliders[i] = new Slider { Maximum = i == 0 ? 360 : 100 };
            _sliders[i].ValueChanged += (_, _) => FromSliders();
            panel.Children.Add(_sliders[i]);
        }
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        (_hex.Parent as Panel)?.Children.Remove(_hex);
        var apply = new Button { Content = "Use hex" };
        apply.Click += (_, _) => { if (Colors.TryParse(_hex.Text, out var c)) { Commit(Colors.Format(c)); Load(); } };
        row.Children.Add(_hex);
        row.Children.Add(apply);
        if (AllowNone)
        {
            var none = new Button { Content = "None" };
            none.Click += (_, _) => { Commit(null); _popup.IsOpen = false; };
            row.Children.Add(none);
        }
        panel.Children.Add(row);

        _popup.Child = new Border { Background = SystemColors.WindowBrush, BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), Padding = new Thickness(8), Child = panel };
        _popup.PlacementTarget = this;
        _popup.Placement = PlacementMode.Left;
        Load();
        _popup.IsOpen = true;
    }

    private void Load()
    {
        _loading = true;
        var c = Colors.TryParse(_value, out var parsed) ? parsed : SKColors.Black;
        c.ToHsv(out var h, out var s, out var v);
        _sliders[0].Value = h; _sliders[1].Value = s; _sliders[2].Value = v; _sliders[3].Value = c.Alpha / 2.55;
        _hex.Text = Colors.Format(c);
        _loading = false;
    }

    private void FromSliders()
    {
        if (_loading) return;
        var c = SKColor.FromHsv((float)_sliders[0].Value, (float)_sliders[1].Value, (float)_sliders[2].Value,
            (byte)Math.Round(_sliders[3].Value * 2.55));
        _hex.Text = Colors.Format(c);
        Commit(_hex.Text);
    }

    private void Commit(string? value)
    {
        Value = value;
        Picked?.Invoke(value);
    }
}
