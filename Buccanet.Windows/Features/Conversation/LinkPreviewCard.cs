using Buccanet.Sdk;
using Buccanet.Windows.Design;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Buccanet.Windows.Features.Conversation;

/// <summary>A link's preview inside a bubble, made by the sender's device, so showing it reaches no site.</summary>
public sealed partial class LinkPreviewCard : HyperlinkButton
{
    public LinkPreviewCard(LinkPreview preview)
    {
        if (Uri.TryCreate(preview.Url, UriKind.Absolute, out var uri)) NavigateUri = uri;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(this, "link-card");
        Padding = new Thickness(0);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var text = new StackPanel { Padding = new Thickness(8), Spacing = 2 };
        if (preview.Title is { } title) text.Children.Add(Line(title, "BodyStrongTextBlockStyle", 2));
        if (preview.Description is { } description) text.Children.Add(Line(description, "SecondaryTextStyle", 3));
        text.Children.Add(Line(uri?.Host ?? preview.Url, "MetaTextStyle", 1));
        var card = new StackPanel { CornerRadius = new CornerRadius(6), Background = (Brush)Application.Current.Resources["QuoteBrush"] };
        if (preview.Thumbnail.Length > 0)
        {
            var image = new Image { Stretch = Stretch.UniformToFill, MaxHeight = 160 };
            card.Children.Add(image);
            _ = Load(image, preview.Thumbnail);
        }
        card.Children.Add(text);
        Content = card;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this, Strings.Format("LinkPreviewName", preview.Title ?? preview.Url));
    }

    private static async Task Load(Image image, byte[] thumbnail) => image.Source = await Pictures.FromBytes(thumbnail);

    private static TextBlock Line(string text, string style, int lines) => new()
    {
        Text = text,
        Style = (Style)Application.Current.Resources[style],
        MaxLines = lines,
        TextWrapping = TextWrapping.Wrap,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };
}
