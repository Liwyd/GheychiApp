using Avalonia.Controls;
using Avalonia.VisualTree;
using Gheychi.App.ViewModels;
namespace Gheychi.App.Controls;
public partial class SamsungChatRow : UserControl
{
    public SamsungChatRow()
    {
        InitializeComponent();
        SizeChanged += (_, e) =>
        {
            var selectionWidth = DataContext is ChatMessage { IsSelectionMode: true } ? 30 : 0;
            foreach (var border in this.GetVisualDescendants().OfType<Border>().Where(b => b.Tag as string == "bubble"))
                border.MaxWidth = Math.Clamp(e.NewSize.Width - 108 - selectionWidth, 100, 240);
        };
    }
}
