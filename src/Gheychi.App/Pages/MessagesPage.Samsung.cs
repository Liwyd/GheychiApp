using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Gheychi.App.Controls;
using Gheychi.App.Controls.Settings;
using Gheychi.App.Localization;
using Gheychi.App.Services;
using Gheychi.App.Theming;
using Gheychi.App.Ui;
using Gheychi.App.ViewModels;
using Gheychi.Core.Folders;
using Gheychi.Core.Models;

namespace Gheychi.App.Pages;

public partial class MessagesPage
{
    private SamsungInboxChrome? _samsungChrome;
    private bool _contactsLoading;

    private void InitializeSamsung(MessagesViewModel vm)
    {
        if (!MessageAppearance.OneUi) return;
        OriginalInboxHeader.Bind(IsVisibleProperty, new Binding(nameof(vm.IsSelectionMode)));
        OriginalComposeButton.IsVisible = false;
        ThreadsList.ItemTemplate = (IDataTemplate)this.FindResource("SamsungRow")!;
        _samsungChrome = new SamsungInboxChrome { DataContext = vm };
        _samsungChrome.Bind(IsVisibleProperty, new Binding(nameof(vm.IsNotSelectionMode)));
        _samsungChrome.SearchRequested += OnSearchBarTapped;
        _samsungChrome.ComposeRequested += OnComposeTapped;
        _samsungChrome.TopRequested += () => ScrollAnimator.ToTop(_threadsScroll);
        _samsungChrome.AddFolderRequested += AddSamsungFolder;
        _samsungChrome.FilterRequested += FilterSamsungInbox;
        _samsungChrome.MoreRequested += ShowSamsungMore;
        _samsungChrome.ContactsRequested += LoadSamsungContacts;
        _samsungChrome.ContactRequested += contact => OnComposeRecipientChosen(this, new ComposeRecipient(contact.Phone, contact.Name, null));
        _samsungChrome.FolderRequested += (pill, held) =>
        {
            if (!held) { vm.SelectFolder(pill.Id); return; }
            var folder = IPlatformApplication.Current?.Services.GetService<PreferencesFolderStore>()?.Find(pill.Id);
            _menuPill = pill;
            var menus = Menus;
            menus.FolderMenuTitle.Text = pill.Title;
            menus.FolderRenameItem.IsVisible = folder is { IsSmart: false };
            menus.FolderDeleteItem.IsVisible = folder is not null;
            MenuMotion.Open(menus.FolderMenuOverlay);
        };
        SamsungChromeHost.Children.Add(_samsungChrome);
    }

    private async void AddSamsungFolder()
    {
        try
        {
            if (await SamsungInboxDialogs.AddCategoryAsync() is not { } name) return;
            var store = IPlatformApplication.Current?.Services.GetService<PreferencesFolderStore>();
            var folder = store?.Add(name, FolderRules.DefaultIcon);
            if (folder is not null) Vm?.SelectFolder(folder.Id);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Creating category failed: {ex}"); }
    }

    private async void FilterSamsungInbox()
    {
        try
        {
            var loc = LocalizationManager.Instance;
            var sims = SmsService is null ? [] : (await SmsService.GetActiveSimsAsync()).OrderBy(s => s.SlotIndex).ToArray();
            var choices = new List<(int? Id, string Title)> { (null, loc["Samsung_AllSims"]) };
            choices.AddRange(sims.Select(s => ((int?)s.SubId, s.DisplayName)));
            var selected = Vm?.SamsungSimId;
            var result = await Sheet.ShowAsync<bool>(finish =>
            {
                var body = new StackPanel { Margin = new Thickness(24, 20, 24, 12), Spacing = 4 };
                body.Children.Add(new TextBlock
                {
                    Text = loc["Samsung_ChooseSims"], FontSize = 17, FontWeight = FontWeight.Bold,
                    Foreground = MessageAppearance.Name, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12)
                });
                var radios = new List<(int? Id, TextBlock Mark)>();
                foreach (var choice in choices)
                {
                    var mark = new TextBlock { Text = selected == choice.Id ? "◉" : "○", FontSize = 23,
                        Foreground = MessageAppearance.ChromeText, VerticalAlignment = VerticalAlignment.Center };
                    radios.Add((choice.Id, mark));
                    var row = new Grid { ColumnDefinitions = new ColumnDefinitions("36,*"), MinHeight = 48 };
                    row.Children.Add(mark);
                    var label = new TextBlock { Text = choice.Title, FontSize = 16, FontWeight = FontWeight.SemiBold,
                        Foreground = MessageAppearance.Name, VerticalAlignment = VerticalAlignment.Center };
                    Grid.SetColumn(label, 1);
                    row.Children.Add(label);
                    var id = choice.Id;
                    row.Background = Brushes.Transparent;
                    row.Tapped += (_, _) =>
                    {
                        selected = id;
                        foreach (var radio in radios) radio.Mark.Text = radio.Id == id ? "◉" : "○";
                    };
                    body.Children.Add(row);
                }
                var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), Margin = new Thickness(0, 12, 0, 0) };
                var cancel = Sheet.Button(loc["Chat_Cancel"], false, () => finish(false));
                var ok = Sheet.Button("OK", false, () => finish(true));
                cancel.HorizontalAlignment = HorizontalAlignment.Center;
                ok.HorizontalAlignment = HorizontalAlignment.Center;
                Grid.SetColumn(ok, 1);
                buttons.Children.Add(cancel);
                buttons.Children.Add(ok);
                body.Children.Add(buttons);
                return body;
            }, false);
            if (result) Vm?.SetSamsungSim(selected);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Filtering inbox failed: {ex}"); }
    }

    private void ShowSamsungMore()
    {
        try
        {
            if (_samsungChrome is null) return;
            var loc = LocalizationManager.Instance;
            var menu = new MenuFlyout();
            void Add(string title, Action action)
            {
                var item = new MenuItem { Header = title };
                item.Click += (_, _) => action();
                menu.Items.Add(item);
            }
            if (!_samsungChrome.ShowingContacts)
            {
                Add(loc["Chat_Delete"], () => Vm?.BeginSelectionMode());
                Add(loc["Messages_MarkAsRead"], () => Vm?.MarkFolderRead(Folder.AllId));
                Add(loc["Settings_Folders"], () => MainView.Current?.ShowSettingsScreen(SettingsScreenKind.Folders));
                if (Vm is { } vm)
                    Add(loc["Samsung_ReorderPinned"], async () => { await SamsungInboxDialogs.ReorderPinsAsync(vm); });
                Add(loc["Profile_Starred"], async () => await OpenSearchAsync(starred: true));
                Add(loc["Messages_Archive"], async () => { OnSwipeStarted(); _swipeDragging = false; await SettleArchiveAsync(true, 0, 0); });
            }
            Add(loc["Settings_Blocked"], () => MainView.Current?.ShowSettingsScreen(SettingsScreenKind.Blocked));
            Add(loc["Settings_Trash"], () => MainView.Current?.ShowSettingsScreen(SettingsScreenKind.Trash));
            Add(loc["Tab_Spam"], () => MainView.Current?.ShowSpam());
            Add(loc["Tab_Settings"], () => MainView.Current?.ShowSettings());
            menu.ShowAt(_samsungChrome.MoreButton);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Opening inbox menu failed: {ex}"); }
    }

    private async void LoadSamsungContacts()
    {
        if (_contactsLoading || SmsService is not { } sms) return;
        _contactsLoading = true;
        try
        {
            var contacts = await sms.GetContactsAsync();
            static string GroupOf(string name) => string.IsNullOrWhiteSpace(name) || !char.IsLetter(name.Trim()[0])
                ? "&" : char.ToUpper(name.Trim()[0], System.Globalization.CultureInfo.CurrentCulture).ToString();
            var ordered = contacts.OrderBy(c => GroupOf(c.Name) == "&" ? 0 : 1)
                .ThenBy(c => GroupOf(c.Name), StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            var rows = ordered.Select((c, i) => new ThreadItem
                {
                    Name = c.Name, Phone = c.Number, Preview = c.Number, Time = string.Empty,
                    Initials = ThreadItem.GenerateInitials(c.Name), IsContact = true,
                    ContactGroup = i == 0 || GroupOf(ordered[i - 1].Name) != GroupOf(c.Name) ? GroupOf(c.Name) : string.Empty
                }).ToList();
            for (var i = 0; i < rows.Count; i++)
            {
                var last = i == rows.Count - 1 || rows[i + 1].ShowContactGroup;
                rows[i].SetSection(rows[i].ShowContactGroup, last, last && i < rows.Count - 1);
            }
            _samsungChrome?.SetContacts(rows, LocalizationManager.Instance["Compose_NoContacts"]);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Loading contacts failed: {ex}"); }
        finally { _contactsLoading = false; }
    }
}
