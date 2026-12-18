using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Gheychi.App.Localization;
using Gheychi.App.Theming;
using Gheychi.App.ViewModels;
using Gheychi.Core.Folders;

namespace Gheychi.App.Ui;

public static class SamsungInboxDialogs
{
    public static async Task<string?> AddCategoryAsync()
    {
        var loc = LocalizationManager.Instance;
        var result = await Sheet.ShowAsync<string?>(finish =>
        {
            var body = new StackPanel { Margin = new Thickness(24, 20, 24, 12), Spacing = 12 };
            body.Children.Add(Sheet.Label(loc["Samsung_AddCategory"], 18, MessageAppearance.Name, true));
            var field = new TextBox
            {
                PlaceholderText = loc["Samsung_CategoryName"], MaxLength = FolderRules.MaxNameLength,
                FontSize = 16, Foreground = MessageAppearance.Name, Background = Sheet.Field
            };
            body.Children.Add(field);
            void Submit()
            {
                var name = FolderRules.NormalizeName(field.Text);
                if (name.Length > 0) finish(name);
            }
            field.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter) { e.Handled = true; Submit(); }
            };
            var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
            var cancel = Sheet.Button(loc["Chat_Cancel"], false, () => finish(null));
            var add = Sheet.Button(loc["Folder_Save"], false, Submit);
            cancel.HorizontalAlignment = add.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(add, 1);
            buttons.Children.Add(cancel);
            buttons.Children.Add(add);
            void Sync() => add.Opacity = string.IsNullOrWhiteSpace(field.Text) ? .45 : 1;
            field.TextChanged += (_, _) => Sync();
            Sync();
            body.Children.Add(buttons);
            DispatcherTimer.RunOnce(() => field.Focus(), TimeSpan.FromMilliseconds(280));
            return body;
        }, null);
        return result;
    }

    public static Task<bool> ReorderPinsAsync(MessagesViewModel vm)
    {
        var loc = LocalizationManager.Instance;
        return Sheet.ShowAsync<bool>(finish =>
        {
            var body = new StackPanel { Margin = new Thickness(20, 16, 20, 12), Spacing = 8 };
            body.Children.Add(Sheet.Label(loc["Samsung_ReorderPinned"], 18, MessageAppearance.Name, true));
            var rows = new StackPanel();
            void Refresh()
            {
                rows.Children.Clear();
                var pins = vm.SamsungPinnedThreads;
                if (pins.Count == 0)
                    rows.Children.Add(Sheet.Label(loc["Samsung_NoPinned"], 15, MessageAppearance.Secondary));
                for (var i = 0; i < pins.Count; i++)
                {
                    var thread = pins[i];
                    var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), MinHeight = 48 };
                    row.Children.Add(new TextBlock
                    {
                        Text = thread.Name, FontSize = 16, Foreground = MessageAppearance.Name,
                        VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
                    });
                    var up = Sheet.Button("↑", false, () => { vm.MoveSamsungPinned(thread.ThreadId, -1); Refresh(); });
                    var down = Sheet.Button("↓", false, () => { vm.MoveSamsungPinned(thread.ThreadId, 1); Refresh(); });
                    up.IsEnabled = i > 0;
                    down.IsEnabled = i < pins.Count - 1;
                    up.Opacity = up.IsEnabled ? 1 : .35;
                    down.Opacity = down.IsEnabled ? 1 : .35;
                    Avalonia.Automation.AutomationProperties.SetName(up, loc["Folder_MoveUp"]);
                    Avalonia.Automation.AutomationProperties.SetName(down, loc["Folder_MoveDown"]);
                    Grid.SetColumn(up, 1);
                    Grid.SetColumn(down, 2);
                    row.Children.Add(up);
                    row.Children.Add(down);
                    rows.Children.Add(row);
                }
            }
            Refresh();
            body.Children.Add(new ScrollViewer { MaxHeight = Sheet.MaxBodyHeight(), Content = rows });
            var done = Sheet.Button("OK", false, () => finish(true));
            done.HorizontalAlignment = HorizontalAlignment.Right;
            body.Children.Add(done);
            return body;
        }, false);
    }
}
