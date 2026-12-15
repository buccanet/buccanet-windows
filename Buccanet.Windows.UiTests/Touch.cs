using System.Drawing;
using System.Runtime.InteropServices;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// Real touch, injected through Windows as a finger on the screen: a swipe, a press held, a press held then slid, a
/// double tap and a pinch, each in small steps the app receives as it would from a touch screen.
/// </summary>
public static class Touch
{
    private const int PointerTouch = 2;
    private const uint Down = 0x10000 | 0x2 | 0x4;
    private const uint Update = 0x20000 | 0x2 | 0x4;
    private const uint Up = 0x40000;
    private const int Steps = 12;
    private static bool _ready;

    public static void Swipe(Point from, Point to)
    {
        Inject([Contact(0, from, Down)]);
        for (var step = 1; step <= Steps; step++) Inject([Contact(0, Between(from, to, step), Update)]);
        Inject([Contact(0, to, Up)]);
    }

    public static void Hold(Point at, TimeSpan time) => Slide(at, at, time);

    /// <summary>A finger put down and kept still for a while, then moved to another place and lifted there.</summary>
    public static void Slide(Point from, Point to, TimeSpan still) => Along(still, from, to);

    /// <summary>A finger put down at the first place and kept still for a while, then moved through each next place.</summary>
    public static void Along(TimeSpan still, params Point[] places)
    {
        Inject([Contact(0, places[0], Down)]);
        var until = DateTime.UtcNow + still;
        while (DateTime.UtcNow < until) Inject([Contact(0, places[0], Update)]);
        for (var leg = 1; leg < places.Length; leg++)
        {
            for (var step = 1; step <= Steps; step++) Inject([Contact(0, Between(places[leg - 1], places[leg], step), Update)]);
        }
        Inject([Contact(0, places[^1], Up)]);
    }

    public static void Tap(Point at)
    {
        Inject([Contact(0, at, Down)]);
        Inject([Contact(0, at, Up)]);
    }

    /// <summary>Two taps at one place, each a new contact as a finger lifted and put down again makes.</summary>
    public static void DoubleTap(Point at)
    {
        for (var tap = 0; tap < 2; tap++)
        {
            Inject([Contact(0, at, Down)]);
            Inject([Contact(0, at, Up)]);
            Thread.Sleep(80);
        }
    }

    /// <summary>Two fingers moving apart from the centre, from one gap to the other.</summary>
    public static void Pinch(Point centre, int fromGap, int toGap)
    {
        Point Left(int gap) => new(centre.X - gap / 2, centre.Y);
        Point Right(int gap) => new(centre.X + gap / 2, centre.Y);
        Inject([Contact(0, Left(fromGap), Down), Contact(1, Right(fromGap), Down)]);
        for (var step = 1; step <= Steps; step++)
        {
            var gap = fromGap + (toGap - fromGap) * step / Steps;
            Inject([Contact(0, Left(gap), Update), Contact(1, Right(gap), Update)]);
        }
        Inject([Contact(0, Left(toGap), Up), Contact(1, Right(toGap), Up)]);
    }

    /// <summary>Each contact sent, beside the screenshots, to set against what the app's trace says it received.</summary>
    private static void Log(string line)
    {
        var folder = Environment.GetEnvironmentVariable("SCREENSHOTS") ?? Path.Combine(Path.GetTempPath(), "buccanet-screens");
        Directory.CreateDirectory(folder);
        File.AppendAllText(Path.Combine(folder, "touch-injected.log"), line + Environment.NewLine);
    }

    private static string Phase(uint flags) => (flags & Up) != 0 ? "up" : (flags & 0x10000) != 0 ? "down" : "move";

    private static Point Between(Point from, Point to, int step) =>
        new(from.X + (to.X - from.X) * step / Steps, from.Y + (to.Y - from.Y) * step / Steps);

    private static void Inject(PointerTouchInfo[] contacts)
    {
        if (!_ready)
        {
            if (!InitializeTouchInjection(10, 3)) throw new InvalidOperationException($"touch injection: {Marshal.GetLastWin32Error()}");
            _ready = true;
        }
        if (!InjectTouchInput((uint)contacts.Length, contacts)) throw new InvalidOperationException($"touch input: {Marshal.GetLastWin32Error()}");
        Log($"{DateTime.UtcNow:O} {string.Join(", ", contacts.Select(c => $"{c.Pointer.Id} {Phase(c.Pointer.Flags)} {c.Pointer.Location.X},{c.Pointer.Location.Y}"))}");
        Thread.Sleep(16);
    }

    private static PointerTouchInfo Contact(uint id, Point at, uint flags) => new()
    {
        Pointer = new PointerInfo { Type = PointerTouch, Id = id, Flags = flags, Location = at },
        Mask = 0x1 | 0x4,
        Contact = new Rect { Left = at.X - 2, Top = at.Y - 2, Right = at.X + 2, Bottom = at.Y + 2 },
        Pressure = 32000,
    };

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool InitializeTouchInjection(uint maxCount, uint feedback);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool InjectTouchInput(uint count, [In] PointerTouchInfo[] contacts);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointerInfo
    {
        public int Type;
        public uint Id;
        public uint FrameId;
        public uint Flags;
        public IntPtr SourceDevice;
        public IntPtr Target;
        public Point Location;
        public Point HimetricLocation;
        public Point LocationRaw;
        public Point HimetricLocationRaw;
        public uint Time;
        public uint HistoryCount;
        public int InputData;
        public uint KeyStates;
        public ulong PerformanceCount;
        public int ButtonChangeType;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointerTouchInfo
    {
        public PointerInfo Pointer;
        public uint TouchFlags;
        public uint Mask;
        public Rect Contact;
        public Rect ContactRaw;
        public uint Orientation;
        public uint Pressure;
    }
}
