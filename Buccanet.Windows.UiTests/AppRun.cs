using System.Diagnostics;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.UIA3;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// One launch of the built app, found through UI Automation by automation id. BUCCANET_APP names the executable,
/// SCREENSHOTS the folder each step's screenshot goes to.
/// </summary>
public sealed class AppRun : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
    private readonly Application _app;
    private readonly UIA3Automation _automation;

    private AppRun(Application app, UIA3Automation automation, Window window)
    {
        _app = app;
        _automation = automation;
        Window = window;
    }

    public Window Window { get; }

    public static AppRun Start(string data, string? theme = null, string? language = null)
    {
        var exe = Environment.GetEnvironmentVariable("BUCCANET_APP") ?? throw new InvalidOperationException("BUCCANET_APP names the app to test.");
        var start = new ProcessStartInfo(exe) { UseShellExecute = false };
        start.Environment["BUCCANET_DATA"] = data;
        start.Environment["BUCCANET_RELAY"] = SecondDevice.Relay;
        if (theme is not null) start.Environment["BUCCANET_THEME"] = theme;
        if (language is not null) start.Environment["BUCCANET_LANGUAGE"] = language;
        var app = Application.Launch(start);
        var automation = new UIA3Automation();
        var window = app.GetMainWindow(automation, TimeSpan.FromSeconds(60)) ?? throw new InvalidOperationException("The app showed no window.");
        window.SetForeground();
        return new AppRun(app, automation, window);
    }

    /// <summary>The element of an automation id, in the window or in a popup or dialog it opened.</summary>
    public AutomationElement Find(string id, Func<AutomationElement, bool>? where = null)
    {
        var found = Retry.WhileNull(() => Search(id, where), Patience, TimeSpan.FromMilliseconds(250), throwOnTimeout: false, ignoreException: true).Result;
        return found ?? throw new TimeoutException($"No element {id} appeared.");
    }

    public AutomationElement? TryFind(string id, Func<AutomationElement, bool>? where = null) => Search(id, where);

    private AutomationElement? Search(string id, Func<AutomationElement, bool>? where)
    {
        bool Matches(AutomationElement e) => where is null || where(e);
        var inWindow = Window.FindAllDescendants(cf => cf.ByAutomationId(id)).FirstOrDefault(Matches);
        return inWindow ?? _automation.GetDesktop().FindAllDescendants(cf => cf.ByAutomationId(id)).FirstOrDefault(Matches);
    }

    /// <summary>Waits until an element of this id has a name containing every word given.</summary>
    public AutomationElement WaitNamed(string id, params string[] words) =>
        Find(id, e => words.All(word => (e.Name ?? "").Contains(word, StringComparison.CurrentCultureIgnoreCase)));

    public void Click(string id, Func<AutomationElement, bool>? where = null)
    {
        var element = Find(id, where);
        if (element.Patterns.Invoke.IsSupported) element.Patterns.Invoke.Pattern.Invoke();
        else element.Click();
        Wait.UntilInputIsProcessed();
    }

    public void Type(string id, string text)
    {
        var element = Find(id);
        element.Focus();
        element.Click();
        Keyboard.Type(text);
        Wait.UntilInputIsProcessed();
    }

    public string Value(string id) => Find(id).Patterns.Value.Pattern.Value.Value;

    public void Resize(int width, int height)
    {
        Window.Patterns.Transform.Pattern.Resize(width, height);
        Wait.UntilInputIsProcessed();
    }

    /// <summary>Saves the screen as it is now under the step's name, for a person to look at.</summary>
    public void Shot(string name)
    {
        var folder = Environment.GetEnvironmentVariable("SCREENSHOTS") ?? Path.Combine(Path.GetTempPath(), "buccanet-screens");
        Directory.CreateDirectory(folder);
        Thread.Sleep(400);
        Capture.Screen().ToFile(Path.Combine(folder, name + ".png"));
    }

    public void Dispose()
    {
        _app.Close();
        if (!_app.HasExited) _app.Kill();
        _automation.Dispose();
    }
}
