using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Vectorite.Core;

namespace Vectorite;

/// <summary>Stays open so several emoji can be inserted. Thumbnails are drawn with Skia to get colour.</summary>
public sealed class EmojiWindow : Window
{
    private static readonly (string Name, string Items)[] Sets =
    {
        ("Symbols", "⭐ 🌟 ✨ ⚡ 🔥 💧 ❄️ 🌈 ☀️ 🌙 ☁️ ❤️ 🧡 💛 💚 💙 💜 🖤 ✅ ❌ ❓ ❗ ➕ ➖ ♻️ ⚠️ 🚫 💯 🔔 🔒 🔓 🔑 🛡️ ⚙️ 🔧 🔨 🛠️ 🧲 🔗 📌 📍 🏁 🚩 ▶️ ⏸️ 🔄 ♾️ ☯️ ☮️ ✔️ ✖️ ⬆️ ⬇️ ⬅️ ➡️ 💡 🎯 🏆 🥇 💎 👑"),
        ("Tech", "💻 🖥️ 🖨️ ⌨️ 🖱️ 📱 ⌚ 📷 📹 🎥 📺 📻 🎙️ 🎧 🔊 🔋 🔌 💾 💿 📀 🗄️ 🗃️ 📁 📂 📄 📝 📊 📈 📉 📋 📎 ✂️ 🖊️ ✏️ 🖌️ 🖍️ 📚 📖 🔖 🏷️ 💰 💳 🧾 ✉️ 📧 📨 📦 🗑️ 🔍 🔎 📡 🛰️ 🤖 👾 🎮 🕹️ 🧠 🧩 🧪 🔬 🔭 ⚗️ 🧬"),
        ("Faces", "😀 😃 😄 😁 😆 😅 😂 🙂 🙃 😉 😊 😇 🥰 😍 🤩 😘 😋 😜 🤪 🤓 😎 🥳 🤔 🤨 😐 😶 🙄 😏 😴 🤯 😱 😢 😭 😡 🤖 👻 💀 👽 🎃 😺 👍 👎 👌 ✌️ 🤞 👏 🙌 🤝 🙏 💪 👀 👤 👥 👨‍💻 👩‍💻 🧑‍🚀 🧑‍🎨 🧑‍🔧"),
        ("Nature", "🐶 🐱 🐭 🐹 🐰 🦊 🐻 🐼 🐨 🐯 🦁 🐮 🐷 🐸 🐵 🐔 🐧 🐦 🦅 🦆 🦉 🐺 🐴 🦄 🐝 🦋 🐌 🐞 🐢 🐍 🐙 🦀 🐬 🐳 🦈 🌵 🎄 🌲 🌳 🌴 🌱 🌿 🍀 🍁 🍂 🌺 🌻 🌹 🌷 🌍 🌎 🌏 🪐 🌊 🏔️ 🌋"),
        ("Objects", "🚀 ✈️ 🚁 🚗 🚕 🚌 🚚 🚲 ⛵ 🚢 🚂 🏠 🏡 🏢 🏭 🏰 🗼 ⛺ 🎁 🎈 🎉 🎊 🎨 🎭 🎪 🎬 🎤 🎵 🎶 🎸 🎹 🥁 ⚽ 🏀 🏈 🎾 🎲 ♟️ 🍎 🍌 🍇 🍓 🍒 🍑 🍕 🍔 🍟 🌮 🍣 🍩 🍪 🎂 ☕ 🍵 🍺 🍷 🧭 🗺️ ⏰ ⏳ 📅 🛒")
    };

    private static readonly Dictionary<string, BitmapImage> Thumbnails = new();
    public event Action<string>? Picked;

    public EmojiWindow()
    {
        Title = "Insert emoji";
        Width = 470; Height = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;

        var tabs = new TabControl();
        foreach (var (name, items) in Sets)
        {
            var wrap = new WrapPanel();
            var tab = new TabItem { Header = name, Content = new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
            tab.Loaded += (_, _) => Fill(wrap, items);
            tab.IsVisibleChanged += (_, _) => Fill(wrap, items);
            tabs.Items.Add(tab);
        }
        tabs.SelectionChanged += (_, _) =>
        {
            if (tabs.SelectedItem is TabItem { Content: ScrollViewer { Content: WrapPanel w } }) Fill(w, Sets[tabs.SelectedIndex].Items);
        };

        var custom = new TextBox { Width = 220, ToolTip = "Press Win + . here for every emoji" };
        var insert = new Button { Content = "Insert typed" };
        insert.Click += (_, _) => { if (custom.Text.Length > 0) Picked?.Invoke(custom.Text); };
        var bottom = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6) };
        bottom.Children.Add(new TextBlock { Text = "Any other (Win + .):", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        bottom.Children.Add(custom);
        bottom.Children.Add(insert);

        var dock = new DockPanel();
        DockPanel.SetDock(bottom, Dock.Bottom);
        dock.Children.Add(bottom);
        dock.Children.Add(tabs);
        Content = dock;
    }

    private void Fill(WrapPanel wrap, string items)
    {
        if (wrap.Children.Count > 0) return;
        foreach (var emoji in items.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var button = new Button
            {
                Width = 42, Height = 42, Padding = new Thickness(4), ToolTip = emoji,
                Content = new Image { Source = Thumbnail(emoji) }
            };
            button.Click += (_, _) => Picked?.Invoke(emoji);
            wrap.Children.Add(button);
        }
    }

    private static BitmapImage Thumbnail(string emoji)
    {
        if (Thumbnails.TryGetValue(emoji, out var image)) return image;
        var shape = new Shape { Kind = ShapeKind.Text, Text = emoji, Fill = "#111827" };
        var layout = TextLayout.Layout(shape);
        float k = 64 / Math.Max(layout.Width, layout.Height);
        shape.Width = layout.Width * k; shape.Height = layout.Height * k;
        shape.X = (64 - shape.Width) / 2; shape.Y = (64 - shape.Height) / 2;
        var doc = new Document { Width = 64, Height = 64, Shapes = { shape } };
        image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = new MemoryStream(Raster.Png(doc, 64, 64));
        image.EndInit();
        image.Freeze();
        return Thumbnails[emoji] = image;
    }
}
