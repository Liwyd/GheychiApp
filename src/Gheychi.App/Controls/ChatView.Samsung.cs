using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Gheychi.App.Localization;
using Gheychi.App.Platforms.Android;
using Gheychi.App.Theming;
using Gheychi.App.Ui;
using Gheychi.App.ViewModels;

namespace Gheychi.App.Controls;

public partial class ChatView
{
    private void InitializeSamsungChat()
    {
        if (!MessageAppearance.OneUi) return;
        var selector = (ChatTemplateSelector)this.FindResource("ChatSelector")!;
        var template = (IDataTemplate)this.FindResource("SamsungMessage")!;
        selector.IncomingTemplate = selector.IncomingLinkTemplate = selector.OutgoingTemplate = selector.OutgoingLinkTemplate = template;
        Composer.ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto");
        Grid.SetColumn(ComposerInput, 1);
        Grid.SetColumn(SimButton, 0);
        SimButton.Width = SimButton.Height = 36;
        SimButton.Background = Brushes.Transparent;
        SimButton.Margin = new Thickness(0, 0, 12, 0);
        // Keep the SIM control and its accessible name; the plus opens the existing SIM chooser.
        if (SimButton.Child is Control previous)
        {
            previous.IsVisible = false;
            SimButton.Child = null;
            SimButton.Child = new Panel
            {
                Children =
                {
                    previous,
                    new Avalonia.Controls.Shapes.Path
                    {
                        Data = Geometry.Parse("M12,3V21M3,12H21"), Stroke = MessageAppearance.ChromeText,
                        StrokeThickness = 1.4, Width = 20, Height = 20, Stretch = Stretch.Uniform,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                    }
                }
            };
        }
        ComposerInput.Background = MessageAppearance.ComposerFill;
        ComposerInput.BorderThickness = default;
        ComposerInput.MinHeight = 36;
        ComposerInput.CornerRadius = new CornerRadius(18);
        MessageEntry.Padding = new Thickness(0, 6);
        MessageEntry.FontFamily = MessageAppearance.Font;
        MessageEntry.FontSize = MessageAppearance.ChatBodySize;
        MessageEntry.PlaceholderText = string.Empty;
        EmojiButton.Width = EmojiButton.Height = 28;
        SendButton.Width = SendButton.Height = 36;
        SendButton.CornerRadius = new CornerRadius(18);
        SendButton.Background = MessageAppearance.OutgoingBubble;
        SamsungVoiceButton.IsVisible = true;
    }

    private async void OnSamsungVoiceTapped(object? sender, TappedEventArgs e)
    {
        try
        {
            var text = await SamsungDictation.RequestAsync(LocalizationManager.Instance["Chat_MessageHint"]);
            if (!string.IsNullOrWhiteSpace(text) && Vm is { } vm)
                vm.Draft = string.IsNullOrWhiteSpace(vm.Draft) ? text : vm.Draft + " " + text;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Dictation unavailable: {ex}");
            Toast.Show(LocalizationManager.Instance["Samsung_DictationUnavailable"]);
        }
    }
}
