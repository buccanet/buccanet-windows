using System.Drawing;
using System.Runtime.InteropServices;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// The mouse moved as a hand moves it, through Windows' input queue. Placing the cursor directly reaches the app's
/// presses on the runner's desktop but none of the moves in between, so a drag goes through here.
/// </summary>
public static class MouseInput
{
    private const uint Move = 0x0001;
    private const uint LeftDown = 0x0002;
    private const uint LeftUp = 0x0004;
    private const uint Absolute = 0x8000;
    private const int Steps = 10;

    public static void MoveTo(Point at) => Send(at, Move);

    /// <summary>The left button pressed where the mouse is moved to, and held.</summary>
    public static void Press(Point at) => Send(at, Move | LeftDown);

    /// <summary>The left button let go where the mouse is moved to.</summary>
    public static void Release(Point at) => Send(at, Move | LeftUp);

    /// <summary>Pressed at one point, moved in steps the app sees one by one, released at the other.</summary>
    public static void Drag(Point from, Point to)
    {
        Send(from, Move);
        Send(from, Move | LeftDown);
        for (var step = 1; step <= Steps; step++)
        {
            Send(new Point(from.X + (to.X - from.X) * step / Steps, from.Y + (to.Y - from.Y) * step / Steps), Move);
            Thread.Sleep(30);
        }
        Send(to, Move | LeftUp);
    }

    private static void Send(Point at, uint flags)
    {
        var input = new Input
        {
            Type = 0,
            Mouse = new MouseData
            {
                X = at.X * 65535 / (GetSystemMetrics(0) - 1),
                Y = at.Y * 65535 / (GetSystemMetrics(1) - 1),
                Flags = flags | Absolute,
            },
        };
        if (SendInput(1, [input], Marshal.SizeOf<Input>()) != 1) throw new InvalidOperationException($"mouse input: {Marshal.GetLastWin32Error()}");
        Thread.Sleep(16);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, [In] Input[] inputs, int size);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseData
    {
        public int X;
        public int Y;
        public uint Data;
        public uint Flags;
        public uint Time;
        public IntPtr Extra;
    }

    /// <summary>One input: its type, then the mouse details in a union as wide as the widest kind, the mouse's.</summary>
    [StructLayout(LayoutKind.Explicit)]
    private struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public MouseData Mouse;
    }
}
