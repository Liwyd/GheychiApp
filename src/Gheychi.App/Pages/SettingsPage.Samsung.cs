using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Gheychi.App.Controls.Settings;
using Gheychi.App.Localization;
using Gheychi.App.Services;
using Gheychi.App.Theming;
using Gheychi.App.Ui;
using Gheychi.App.ViewModels;

namespace Gheychi.App.Pages;

public partial class SettingsPage
{
    private void InitializeSamsungSettings()
    {
        OriginalSettings.IsVisible = false;
        SamsungSettings.IsVisible = true;
        var loc = LocalizationManager.Instance;
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("48,*"), Height = 64, Margin = new Thickness(4, 0, 0, 8) };
        var back = new Border
        {
            Background = Brushes.Transparent,
            Child = new Icon
            {
                Data = IconCatalog.Find("back.png"), Width = 22, Height = 22,
                Foreground = MessageAppearance.ChromeText,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        };
        Avalonia.Automation.AutomationProperties.SetName(back, loc["Chat_Back"]);
        back.Tapped += (_, _) => Ui.MainView.Current?.SelectMessagesTab();
        header.Children.Add(back);
        var title = new TextBlock
        {
            Text = loc["Samsung_MessageSettings"], FontSize = 23, FontWeight = FontWeight.Bold,
            FontFamily = MessageAppearance.Font, Foreground = MessageAppearance.ChromeText,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(title, 1);
        header.Children.Add(title);
        SamsungSettings.Children.Add(header);

        Border Group(params Control[] rows)
        {
            var stack = new StackPanel();
            for (var i = 0; i < rows.Length; i++)
            {
                if (i > 0) stack.Children.Add(new Border
                {
                    Height = 1, Margin = new Thickness(16, 0), Background = MessageAppearance.Separator
                });
                stack.Children.Add(rows[i]);
            }
            return new Border
            {
                Background = MessageAppearance.Surface, CornerRadius = new CornerRadius(24),
                Margin = new Thickness(0, 0, 0, 18), ClipToBounds = true, Child = stack
            };
        }

        Border Row(string label, Action? open, Control? accessory = null)
        {
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinHeight = 52 };
            grid.Children.Add(new TextBlock
            {
                Text = label, FontFamily = MessageAppearance.Font, FontSize = 16, FontWeight = FontWeight.SemiBold,
                Foreground = MessageAppearance.Name, VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            });
            if (accessory is not null)
            {
                Grid.SetColumn(accessory, 1);
                grid.Children.Add(accessory);
            }
            var row = new Border { Padding = new Thickness(18, 0), Background = Brushes.Transparent, Child = grid };
            if (open is not null) row.Tapped += (_, _) => open();
            return row;
        }

        void StatusRow(Border status, string label, Action action)
        {
            var group = Group(Row(label, action));
            group.Bind(Visual.IsVisibleProperty, new Binding(nameof(Visual.IsVisible)) { Source = status });
            SamsungSettings.Children.Add(group);
        }
        StatusRow(DefaultChip, loc["Settings_ChipSms"] + " · " + loc["Settings_NotDefault"], () => OnDefaultChipTapped(null, null!));
        StatusRow(NotificationsChip, loc["Settings_ChipNotifications"] + " · " + loc["Settings_NotificationsOff"], () => OnNotificationsChipTapped(null, null!));
        StatusRow(ContactsChip, loc["Settings_ChipContacts"] + " · " + loc["Settings_ContactsOff"], () => OnContactsChipTapped(null, null!));

        var categories = new ToggleButton { IsChecked = AppPreferences.ShowFolderBar };
        categories.Classes.Add("setting");
        Avalonia.Automation.AutomationProperties.SetName(categories, loc["Samsung_Categories"]);
        categories.IsCheckedChanged += (_, _) =>
        {
            AppPreferences.ShowFolderBar = categories.IsChecked == true;
            IPlatformApplication.Current?.Services.GetService<MessagesViewModel>()?.RefreshFolders();
        };
        SamsungSettings.Children.Add(Group(Row(loc["Samsung_Categories"], null, categories)));
        SamsungSettings.Children.Add(Group(
            Row(loc["Settings_Folders"], () => Open(SettingsScreenKind.Folders)),
            Row(loc["Settings_Trash"], () => Open(SettingsScreenKind.Trash))
        ));

        var messaging = new List<Control>();
        foreach (var (key, kind) in new[]
        {
            ("Settings_Notifications", SettingsScreenKind.Notifications),
            ("Settings_Blocked", SettingsScreenKind.Blocked),
            ("Settings_Spam", SettingsScreenKind.Spam),
            ("Settings_Trusted", SettingsScreenKind.Trusted),
            ("Settings_Analytics", SettingsScreenKind.Analytics),
            ("Settings_Sending", SettingsScreenKind.Sending),
            ("Settings_Codes", SettingsScreenKind.Codes)
        })
            messaging.Add(Row(loc[key], () => Open(kind)));
        if (IPlatformApplication.Current?.Services.GetService<Gheychi.Core.Services.ISmsService>() is not null)
            messaging.Add(Row(loc["Settings_Sims"], () => Open(SettingsScreenKind.Sims)));
        SamsungSettings.Children.Add(Group(messaging.ToArray()));
        SamsungSettings.Children.Add(Group(Row(loc["Settings_Appearance"], () => Open(SettingsScreenKind.Appearance))));
        SamsungSettings.Children.Add(new TextBlock
        {
            Text = loc["Samsung_Privacy"], FontSize = 13, FontWeight = FontWeight.SemiBold,
            Foreground = MessageAppearance.Secondary, Margin = new Thickness(18, 0, 0, 8)
        });
        SamsungSettings.Children.Add(Group(Row(loc["Settings_Privacy"], () => Open(SettingsScreenKind.Privacy))));
        var about = new List<Control>();
#if SELF_UPDATE
        if (_appUpdates is not null)
            about.Add(Row(loc["Settings_AppUpdate"], () => Open(SettingsScreenKind.About)));
#endif
        about.Add(Row(loc["Settings_About"], () => Open(SettingsScreenKind.About)));
        if (AppBuildFeatures.FeedbackAndSpamReportingEnabled)
            about.Add(Row(loc["Help_Feedback"], () => OnHelpTapped(null, null!)));
        SamsungSettings.Children.Add(Group(about.ToArray()));
    }
}
