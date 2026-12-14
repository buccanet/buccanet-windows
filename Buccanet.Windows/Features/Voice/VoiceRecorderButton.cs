using Buccanet.Windows.Design;
using Buccanet.Windows.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Buccanet.Windows.Features.Voice;

/// <summary>
/// The microphone: hold it to record and slide while holding, or press Enter or Space on it to record hands free.
/// The button releases its capture of the pointer as it is let go, before the released event reaches this class, so
/// a capture lost with the pointer up ends the hold; a capture taken away while the pointer is still down, by another
/// window or a dialog, keeps the recording going hands free, since the person did not let go.
/// </summary>
public sealed partial class VoiceRecorderButton : Button
{
    private global::Windows.Foundation.Point _origin;
    private bool _holding;
    private bool _held;

    public VoiceRecorderButton()
    {
        Style = (Style)Application.Current.Resources["IconButtonStyle"];
        Content = new FontIcon { Glyph = Glyphs.Microphone, FontSize = 16 };
        VerticalAlignment = VerticalAlignment.Bottom;
        ToolTipService.SetToolTip(this, Strings.Get("VoiceHold"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this, Strings.Get("VoiceRecord"));
        AddHandler(PointerPressedEvent, new PointerEventHandler(OnPressed), true);
        AddHandler(PointerMovedEvent, new PointerEventHandler(OnMoved), true);
        AddHandler(PointerReleasedEvent, new PointerEventHandler(OnReleased), true);
        AddHandler(PointerCanceledEvent, new PointerEventHandler(OnReleased), true);
        AddHandler(PointerCaptureLostEvent, new PointerEventHandler(OnCaptureLost), true);
        Click += OnClick;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(this, "voice");
    }

    public event Action? HoldStarted;
    public event Action<double, double>? HoldMoved;
    public event Action? HoldEnded;
    public event Action? HandsFree;
    public event Action? HoldTakenAway;

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        _origin = e.GetCurrentPoint(null).Position;
        _holding = CapturePointer(e.Pointer);
        _held = true;
        Core.TraceLog.Write($"voice button: pressed by {e.Pointer.PointerDeviceType}, held {_holding}");
        if (_holding) HoldStarted?.Invoke();
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_holding) return;
        var at = e.GetCurrentPoint(null).Position;
        Core.TraceLog.Write($"voice button: moved {at.X - _origin.X:0},{at.Y - _origin.Y:0}");
        HoldMoved?.Invoke(at.X - _origin.X, at.Y - _origin.Y);
    }

    private void OnReleased(object sender, PointerRoutedEventArgs e)
    {
        Core.TraceLog.Write($"voice button: released or canceled while holding {_holding}");
        if (!_holding) return;
        _holding = false;
        ReleasePointerCapture(e.Pointer);
        HoldEnded?.Invoke();
    }

    private void OnCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        var down = e.Pointer.IsInContact;
        Core.TraceLog.Write($"voice button: capture lost while holding {_holding}, pointer down {down}");
        if (!_holding) return;
        _holding = false;
        if (down) HoldTakenAway?.Invoke();
        else HoldEnded?.Invoke();
    }

    /// <summary>A click that did not come from holding the pointer comes from the keyboard: record hands free.</summary>
    private void OnClick(object sender, RoutedEventArgs e)
    {
        if (_held)
        {
            _held = false;
            return;
        }
        HandsFree?.Invoke();
    }
}
