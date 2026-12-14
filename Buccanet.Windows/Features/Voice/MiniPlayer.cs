using Buccanet.Windows.Design;
using Buccanet.Windows.Localization;
using Buccanet.Windows.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Buccanet.Windows.Features.Voice;

/// <summary>The small player that keeps a voice message going outside its room: who, where it is, pause and stop.</summary>
public sealed partial class MiniPlayer : Grid
{
    private readonly Button _toggle = new() { Style = (Style)Application.Current.Resources["IconButtonStyle"] };
    private readonly TextBlock _who = new() { Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _time = new() { Style = (Style)Application.Current.Resources["MetaTextStyle"] };
    private Func<string?>? _openRoom;

    public MiniPlayer()
    {
        Padding = new Thickness(12, 6, 8, 6);
        ColumnSpacing = 8;
        Background = (Brush)Application.Current.Resources["AcrylicInAppFillColorDefaultBrush"];
        BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"];
        BorderThickness = new Thickness(0, 1, 0, 0);
        foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
        {
            ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _who, _time } };
        var stop = new Button { Content = new FontIcon { Glyph = Glyphs.Close, FontSize = 12 }, Style = (Style)Application.Current.Resources["IconButtonStyle"] };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(stop, Strings.Get("VoiceStopPlaying"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(stop, "mini-player-stop");
        SetColumn(text, 1);
        SetColumn(stop, 2);
        Children.Add(_toggle);
        Children.Add(text);
        Children.Add(stop);
        _toggle.Click += (_, _) =>
        {
            if (VoicePlayer.Shared.Playing) VoicePlayer.Shared.Pause();
            else if (VoicePlayer.Shared is { Message: { } message, Voice: { } voice }) _ = VoicePlayer.Shared.PlayAsync(message, voice, []);
        };
        stop.Click += (_, _) => VoicePlayer.Shared.Stop();
        VoicePlayer.Shared.Changed += Show;
        Visibility = Visibility.Collapsed;
    }

    /// <summary>Names the open room, so the player hides while its voice message is in view.</summary>
    public void Follow(Func<string?> openRoom) => _openRoom = openRoom;

    public void Show()
    {
        var player = VoicePlayer.Shared;
        var message = player.Message;
        Visibility = message is not null && message.RoomId != _openRoom?.Invoke() ? Visibility.Visible : Visibility.Collapsed;
        if (message is null) return;
        _who.Text = message.Own ? Strings.Get("You") : message.AuthorName;
        _time.Text = $"{TimeLabels.Duration(player.Position)} / {TimeLabels.Duration(player.Length)}";
        _toggle.Content = Optics.Icon(player.Playing ? Glyphs.Pause : Glyphs.Play, 16);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_toggle, Strings.Get(player.Playing ? "VoicePause" : "VoicePlay"));
    }
}
