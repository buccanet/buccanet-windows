using System.Diagnostics;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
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

    private readonly string _data;
    private bool _closed;

    private AppRun(Application app, UIA3Automation automation, Window window, string data)
    {
        _data = data;
        _app = app;
        _automation = automation;
        Window = window;
    }

    public Window Window { get; }

    /// <summary>What a scenario's screenshots start with, so scenarios keep apart in one folder.</summary>
    public string Prefix { get; set; } = "";

    /// <param name="environment">More choices for the app, as a sound file to record from or an answer for Windows Hello.</param>
    public static AppRun Start(string data, string? theme = null, string? language = null, IReadOnlyDictionary<string, string>? environment = null)
    {
        var exe = Environment.GetEnvironmentVariable("BUCCANET_APP") ?? throw new InvalidOperationException("BUCCANET_APP names the app to test.");
        var start = new ProcessStartInfo(exe) { UseShellExecute = false };
        start.Environment["BUCCANET_DATA"] = data;
        start.Environment["BUCCANET_RELAY"] = SecondDevice.Relay;
        if (theme is not null) start.Environment["BUCCANET_THEME"] = theme;
        if (language is not null) start.Environment["BUCCANET_LANGUAGE"] = language;
        foreach (var (name, value) in environment ?? new Dictionary<string, string>()) start.Environment[name] = value;
        var app = Application.Launch(start);
        var automation = new UIA3Automation();
        var window = app.GetMainWindow(automation, TimeSpan.FromSeconds(60)) ?? throw new InvalidOperationException("The app showed no window.");
        var run = new AppRun(app, automation, window, data);
        run.Maximize();
        return run;
    }

    /// <summary>The element of an automation id, in the window or in a popup or dialog it opened.</summary>
    /// <param name="patience">How long to wait; the walks' usual patience when null.</param>
    public AutomationElement Find(string id, Func<AutomationElement, bool>? where = null, TimeSpan? patience = null)
    {
        var found = Retry.WhileNull(() => Search(id, where), patience ?? Patience, TimeSpan.FromMilliseconds(250), throwOnTimeout: false, ignoreException: true).Result;
        if (found is not null) return found;
        Shot("missing-" + id);
        throw new TimeoutException($"No element {id} appeared.");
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
        Find(id, e => words.All(word => AppRun.NameOf(e).Contains(word, StringComparison.CurrentCultureIgnoreCase)));

    /// <summary>Fills the runner's screen and comes in front of its console, so input and screenshots reach the app.</summary>
    public void Maximize()
    {
        var window = Window.Patterns.Window.Pattern;
        // A window said to be maximized can still sit off the screen it fills, as after the display changed: restored
        // first, it maximizes on the screen as it is now.
        if (window.WindowVisualState.Value == FlaUI.Core.Definitions.WindowVisualState.Maximized) window.SetWindowVisualState(FlaUI.Core.Definitions.WindowVisualState.Normal);
        window.SetWindowVisualState(FlaUI.Core.Definitions.WindowVisualState.Maximized);
        Front();
    }

    private void Front()
    {
        Window.SetForeground();
        Wait.UntilInputIsProcessed();
    }

    public void Click(string id, Func<AutomationElement, bool>? where = null)
    {
        Activate(Find(id, where));
    }

    /// <summary>Presses an element the way it takes input: invoked, toggled, or focused and given Space.</summary>
    public void Activate(AutomationElement element)
    {
        Front();
        if (element.Patterns.Invoke.IsSupported)
        {
            element.Patterns.Invoke.Pattern.Invoke();
        }
        else if (element.Patterns.Toggle.IsSupported)
        {
            element.Patterns.Toggle.Pattern.Toggle();
        }
        else
        {
            // Toggles, rows and items take the keyboard: focus scrolls them into view, Space presses them.
            element.Focus();
            Keyboard.Press(VirtualKeyShort.SPACE);
        }
        Wait.UntilInputIsProcessed();
    }

    /// <summary>Writes into a field through its value, as UI Automation sets it, and leaves the focus in it.</summary>
    public void Type(string id, string text)
    {
        Front();
        var element = Find(id);
        var field = element.Patterns.Value.IsSupported ? element : element.FindFirstDescendant(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Edit)) ?? element;
        field.Focus();
        if (field.Patterns.Value.IsSupported) field.Patterns.Value.Pattern.SetValue(text);
        else Keyboard.Type(text);
        Wait.UntilInputIsProcessed();
    }

    /// <summary>Presses a key in the app, with the app in front.</summary>
    public void Press(VirtualKeyShort key, string? inField = null)
    {
        Front();
        if (inField is not null) Find(inField).Focus();
        Keyboard.Press(key);
        Wait.UntilInputIsProcessed();
    }

    /// <summary>Opens an element's context menu with the Menu key, as a keyboard user would.</summary>
    public void ContextMenu(AutomationElement element)
    {
        Front();
        element.Focus();
        Keyboard.Press(VirtualKeyShort.APPS);
        Wait.UntilInputIsProcessed();
    }

    /// <summary>Selects the list item that holds an element, as a room row in the room list.</summary>
    public void Select(string id, Func<AutomationElement, bool>? where = null)
    {
        Front();
        var item = Find(id, where);
        while (item is not null && !item.Patterns.SelectionItem.IsSupported) item = item.Parent;
        (item ?? throw new InvalidOperationException($"{id} sits in no list.")).Patterns.SelectionItem.Pattern.Select();
        Wait.UntilInputIsProcessed();
    }

    /// <summary>Opens the context menu of the list item that holds an element, with the Menu key.</summary>
    public void ContextMenuOnItem(string id, Func<AutomationElement, bool>? where = null)
    {
        var item = Find(id, where);
        while (item is not null && !item.Patterns.SelectionItem.IsSupported) item = item.Parent;
        ContextMenu(item ?? throw new InvalidOperationException($"{id} sits in no list."));
    }

    /// <summary>Picks a file in the system file dialog the app opened, by typing its full path.</summary>
    /// <summary>
    /// Picks one file and waits for the dialog to close, since the app's window refuses automation while a closing
    /// modal dialog still owns it.
    /// </summary>
    public void PickFile(string path)
    {
        EnterFileName(path);
        var closed = Retry.WhileTrue(() => FileNameField() is not null, Patience, TimeSpan.FromMilliseconds(250), throwOnTimeout: false, ignoreException: true).Result;
        if (closed) return;
        Shot("file-dialog-stayed");
        throw new TimeoutException("The file dialog stayed open.");
    }

    private void EnterFileName(string path)
    {
        var name = Retry.WhileNull(FileNameField, Patience, TimeSpan.FromMilliseconds(250), throwOnTimeout: false, ignoreException: true).Result;
        if (name is null)
        {
            Shot("missing-file-dialog");
            throw new TimeoutException("The file dialog never opened.");
        }
        name.Patterns.Value.Pattern.SetValue(path);
        name.Focus();
        Keyboard.Press(VirtualKeyShort.ENTER);
        Wait.UntilInputIsProcessed();
    }

    /// <summary>
    /// Picks several files of one folder: the dialog goes to the folder, which empties its name field, then takes their
    /// names in quotes.
    /// </summary>
    public void PickFiles(IReadOnlyList<string> paths)
    {
        var folder = Path.GetDirectoryName(paths[0])!;
        EnterFileName(folder);
        Retry.WhileTrue(() => FileNameField()?.Patterns.Value.Pattern.Value.Value == folder, Patience, TimeSpan.FromMilliseconds(250), throwOnTimeout: false, ignoreException: true);
        PickFile(string.Join(' ', paths.Select(path => $"\"{Path.GetFileName(path)}\"")));
    }

    private AutomationElement? FileNameField() =>
        _app.GetAllTopLevelWindows(_automation)
            .Select(window => window.FindFirstDescendant(cf => cf.ByAutomationId("1148").And(cf.ByControlType(FlaUI.Core.Definitions.ControlType.Edit))))
            .FirstOrDefault(field => field is not null);

    /// <summary>An element anywhere on the desktop whose name is exactly this, as the text of a notification.</summary>
    public AutomationElement? OnDesktop(string name, TimeSpan patience) =>
        Retry.WhileNull(() => _automation.GetDesktop().FindFirstDescendant(cf => cf.ByName(name)), patience, TimeSpan.FromMilliseconds(500), throwOnTimeout: false, ignoreException: true).Result;

    /// <summary>Waits for an element without failing, for what depends on the runner, as a microphone.</summary>
    public AutomationElement? TryWait(string id, Func<AutomationElement, bool>? where, TimeSpan patience) =>
        Retry.WhileNull(() => Search(id, where), patience, TimeSpan.FromMilliseconds(250), throwOnTimeout: false, ignoreException: true).Result;

    /// <summary>An element's name, or empty for an element that has none to give.</summary>
    public static string NameOf(AutomationElement element) => element.Properties.Name.ValueOrDefault ?? "";

    /// <summary>Waits until no element of this id matches any more, as a message deleted or a room archived.</summary>
    public void Gone(string id, Func<AutomationElement, bool>? where = null, TimeSpan? patience = null)
    {
        var gone = Retry.WhileTrue(() => Search(id, where) is not null, patience ?? Patience, TimeSpan.FromMilliseconds(250), throwOnTimeout: false, ignoreException: true).Result;
        if (gone) return;
        Shot("still-" + id);
        throw new TimeoutException($"{id} stayed.");
    }

    /// <summary>Opens a submenu, as Notifications or Add to list in a room's menu.</summary>
    public void Expand(string id)
    {
        Front();
        Find(id).Patterns.ExpandCollapse.Pattern.Expand();
        Wait.UntilInputIsProcessed();
    }

    /// <summary>Adds an item to a list's selection, as a room in the forward sheet or a person in the picker.</summary>
    public void Choose(string listId, string itemName)
    {
        Front();
        var item = Retry.WhileNull(() => Find(listId).FindFirstDescendant(cf => cf.ByName(itemName)), Patience, TimeSpan.FromMilliseconds(250), throwOnTimeout: false, ignoreException: true).Result
            ?? throw new TimeoutException($"No {itemName} in {listId}.");
        while (!item.Patterns.SelectionItem.IsSupported && item.Parent is { } parent) item = parent;
        var selection = item.Patterns.SelectionItem.Pattern;
        var several = selection.SelectionContainer.Value?.Patterns.Selection.PatternOrDefault?.CanSelectMultiple.Value == true;
        if (several) selection.AddToSelection();
        else selection.Select();
        Wait.UntilInputIsProcessed();
    }

    /// <summary>Types keys into the focused field, for what reacts to typing, as the mention picker.</summary>
    public void Keys(string inField, string text)
    {
        Front();
        Find(inField).Focus();
        Keyboard.Press(VirtualKeyShort.END);
        Keyboard.Type(text);
        Wait.UntilInputIsProcessed();
    }

    /// <summary>Presses keys together in the app, as Ctrl+N or Alt+Down.</summary>
    public void Chord(params VirtualKeyShort[] keys)
    {
        Front();
        Keyboard.TypeSimultaneously(keys);
        Wait.UntilInputIsProcessed();
    }

    /// <summary>The texts the window shows now, to tell in outcomes.txt what a step met.</summary>
    public string Texts() => string.Join(" | ", Window.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Text))
        .Select(NameOf).Where(name => name.Length > 0).Take(60));

    /// <summary>Records what a step found about the runner, beside the screenshots.</summary>
    /// <summary>Types where the keyboard focus is, as a person typing on: the caret stays where the app put it.</summary>
    public void TypeHere(string text)
    {
        Front();
        Keyboard.Type(text);
        Wait.UntilInputIsProcessed();
    }

    /// <summary>A fingerprint of what the element of this id shows on screen, to tell a change of its pixels.</summary>
    public string Pixels(string id) => Pixels(Find(id));

    /// <summary>A fingerprint of how an element looks on screen now, to tell two looks of it apart.</summary>
    /// <param name="front">Brings the window in front first; a step that holds the mouse over or down reads it as it is.</param>
    public string Pixels(AutomationElement element, bool front = true)
    {
        if (front) Front();
        using var capture = Capture.Element(element);
        using var stream = new MemoryStream();
        capture.Bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream.ToArray()));
    }

    /// <summary>Drags the mouse across the element of this id, between two points given as shares of its size.</summary>
    public void Drag(string id, (double X, double Y) from, (double X, double Y) to)
    {
        Front();
        var box = Find(id).BoundingRectangle;
        System.Drawing.Point At(double x, double y) => new((int)(box.Left + box.Width * x), (int)(box.Top + box.Height * y));
        Drag(At(from.X, from.Y), At(to.X, to.Y));
    }

    /// <summary>Drags the mouse between two points of the screen as a hand does: pressed, moved in steps, released.</summary>
    public static void Drag(System.Drawing.Point from, System.Drawing.Point to)
    {
        MouseInput.Drag(from, to);
        Wait.UntilInputIsProcessed();
    }

    /// <summary>Double clicks the middle of the element of this id.</summary>
    public void DoubleClick(string id)
    {
        Front();
        Mouse.DoubleClick(Find(id).BoundingRectangle.Center());
        Wait.UntilInputIsProcessed();
    }

    /// <summary>Picks a day in the calendar a date picker opened, as a person clicks it.</summary>
    public void PickDay(DateTime day)
    {
        // Today's cell is named with more than its number, so the number is matched as a word of the name.
        var number = new System.Text.RegularExpressions.Regex($@"(?<!\d){day.Day}(?!\d)");
        bool IsDay(AutomationElement e) => number.IsMatch(NameOf(e));
        // The calendar lays out months around the one in view, so the day is the one inside the calendar's box.
        AutomationElement? Look()
        {
            var calendar = _automation.GetDesktop().FindFirstDescendant(cf => cf.ByClassName("CalendarView"));
            if (calendar is null) return null;
            var box = calendar.BoundingRectangle;
            return calendar.FindAllDescendants().FirstOrDefault(e => IsDay(e) && box.Contains(e.BoundingRectangle.Center()));
        }
        var cell = Retry.WhileNull(Look, Patience, TimeSpan.FromMilliseconds(250), throwOnTimeout: false, ignoreException: true).Result;
        if (cell is null)
        {
            Shot("missing-day");
            throw new TimeoutException($"The calendar showed no {day:d}.");
        }
        while (!cell.Patterns.SelectionItem.IsSupported && !cell.Patterns.Invoke.IsSupported && cell.Parent is { } parent) cell = parent;
        if (cell.Patterns.SelectionItem.IsSupported) cell.Patterns.SelectionItem.Pattern.Select();
        else cell.Patterns.Invoke.Pattern.Invoke();
        Wait.UntilInputIsProcessed();
    }

    /// <summary>How many elements of this id show, in the window and the dialogs it opened.</summary>
    public int Count(string id) => _automation.GetDesktop().FindAllDescendants(cf => cf.ByAutomationId(id)).Length;

    /// <summary>Turns the mouse wheel up over the element of this id, as a person reading back through a room.</summary>
    public void WheelUp(string id, int notches)
    {
        Front();
        Mouse.MoveTo(Find(id).BoundingRectangle.Center());
        Mouse.Scroll(notches);
        Wait.UntilInputIsProcessed();
    }

    /// <summary>Waits until a text in the window or a dialog it opened holds every word given.</summary>
    public AutomationElement WaitText(params string[] words)
    {
        bool Matches(AutomationElement e) => words.All(word => NameOf(e).Contains(word, StringComparison.CurrentCultureIgnoreCase));
        AutomationElement? Look() => Window.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Text)).FirstOrDefault(Matches)
            ?? _automation.GetDesktop().FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Text)).FirstOrDefault(Matches);
        var found = Retry.WhileNull(Look, Patience, TimeSpan.FromMilliseconds(250), throwOnTimeout: false, ignoreException: true).Result;
        if (found is not null) return found;
        Shot("missing-text");
        throw new TimeoutException($"No text with {string.Join(", ", words)} appeared.");
    }

    /// <summary>Waits until the element of this id has the keyboard focus, as the composer when a room opens.</summary>
    public void Focused(string id)
    {
        var focused = Retry.WhileFalse(() => Find(id).Properties.HasKeyboardFocus.ValueOrDefault, Patience, TimeSpan.FromMilliseconds(250), throwOnTimeout: false, ignoreException: true).Result;
        if (focused) return;
        Shot("unfocused-" + id);
        throw new TimeoutException($"{id} never took the focus.");
    }

    /// <summary>Scrolls the element of this id to its top through UI Automation, as a screen reader reading back.</summary>
    public void ScrollToTop(string id) => Find(id).Patterns.Scroll.Pattern.SetScrollPercent(-1, 0);

    public static void Note(string line)
    {
        var folder = Environment.GetEnvironmentVariable("SCREENSHOTS") ?? Path.Combine(Path.GetTempPath(), "buccanet-screens");
        Directory.CreateDirectory(folder);
        File.AppendAllText(Path.Combine(folder, "outcomes.txt"), line + Environment.NewLine);
    }

    /// <summary>The text of a field, or of the field inside a control that holds one, as a search box.</summary>
    public string Value(string id)
    {
        var element = Find(id);
        var field = element.Patterns.Value.IsSupported ? element : element.FindFirstDescendant(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Edit));
        return (field ?? throw new InvalidOperationException($"{id} holds no field.")).Patterns.Value.Pattern.Value.Value;
    }

    /// <summary>Clicks the middle of the element of this id with the mouse, as for a command in a flyout's bar.</summary>
    public void MouseClick(string id)
    {
        Front();
        Mouse.Click(Find(id).BoundingRectangle.Center());
        Wait.UntilInputIsProcessed();
    }

    public void Resize(int width, int height)
    {
        Window.Patterns.Window.Pattern.SetWindowVisualState(FlaUI.Core.Definitions.WindowVisualState.Normal);
        Window.Patterns.Transform.Pattern.Move(0, 0);
        Window.Patterns.Transform.Pattern.Resize(width, height);
        Front();
    }

    /// <summary>The lines of the app's trace so far, read while the app keeps writing it.</summary>
    public string[] TraceLines()
    {
        var log = Path.Combine(_data, "trace.log");
        if (!File.Exists(log)) return [];
        using var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>Keeps the app's error and trace logs beside the screenshots, under the scenario's prefix.</summary>
    private void KeepLogs()
    {
        var folder = Environment.GetEnvironmentVariable("SCREENSHOTS") ?? Path.Combine(Path.GetTempPath(), "buccanet-screens");
        Directory.CreateDirectory(folder);
        foreach (var name in new[] { "errors.log", "trace.log" })
        {
            var log = Path.Combine(_data, name);
            if (File.Exists(log)) File.Copy(log, Path.Combine(folder, Prefix + name), overwrite: true);
        }
    }

    /// <summary>Saves the screen as it is now under the step's name, for a person to look at.</summary>
    /// <param name="front">Brings the window in front first; a step that holds the mouse down keeps the screen as it is.</param>
    public void Shot(string name, bool front = true)
    {
        var folder = Environment.GetEnvironmentVariable("SCREENSHOTS") ?? Path.Combine(Path.GetTempPath(), "buccanet-screens");
        Directory.CreateDirectory(folder);
        if (front) Front();
        Thread.Sleep(front ? 400 : 150);
        Capture.Screen().ToFile(Path.Combine(folder, Prefix + name + ".png"));
    }

    /// <summary>Closes the app as a person does, once, keeping its error log; a scenario that restarts it closes it first.</summary>
    public void Dispose()
    {
        if (_closed) return;
        _closed = true;
        KeepLogs();
        _app.Close();
        if (!_app.HasExited) _app.Kill();
        _automation.Dispose();
    }
}
