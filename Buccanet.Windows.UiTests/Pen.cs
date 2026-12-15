using System.Drawing;
using System.Runtime.InteropServices;

namespace Buccanet.Windows.UiTests;

/// <summary>
/// A real pen, injected through Windows as a synthetic pen device: put down, moved in small steps and lifted, as a
/// hand writing on the screen does.
/// </summary>
public static class Pen
{
    private const int PointerPen = 3;
    private const uint Down = 0x10000 | 0x2 | 0x4;
    private const uint Update = 0x20000 | 0x2 | 0x4;
    private const uint Up = 0x40000;
    private const int Steps = 12;
    private static IntPtr _device;

    public static void Drag(Point from, Point to)
    {
        Inject(from, Down);
        for (var step = 1; step <= Steps; step++)
        {
            Inject(new Point(from.X + (to.X - from.X) * step / Steps, from.Y + (to.Y - from.Y) * step / Steps), Update);
        }
        Inject(to, Up);
    }

    private static void Inject(Point at, uint flags)
    {
        if (_device == IntPtr.Zero)
        {
            _device = CreateSyntheticPointerDevice(PointerPen, 1, 1);
            if (_device == IntPtr.Zero) throw new InvalidOperationException($"pen device: {Marshal.GetLastWin32Error()}");
        }
        var input = new PointerTypeInfo
        {
            Type = PointerPen,
            Pen = new PointerPenInfo
            {
                Pointer = new PointerInfo { Type = PointerPen, Id = 0, Flags = flags, Location = at },
                Mask = 0x1,
                Pressure = (flags & Up) != 0 ? 0u : 512u,
            },
        };
        if (!InjectSyntheticPointerInput(_device, [input], 1)) throw new InvalidOperationException($"pen input: {Marshal.GetLastWin32Error()}");
        Thread.Sleep(16);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CreateSyntheticPointerDevice(int type, uint maxCount, int feedback);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool InjectSyntheticPointerInput(IntPtr device, [In] PointerTypeInfo[] input, uint count);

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
    private struct PointerPenInfo
    {
        public PointerInfo Pointer;
        public uint PenFlags;
        public uint Mask;
        public uint Pressure;
        public uint Rotation;
        public int TiltX;
        public int TiltY;
    }

    /// <summary>
    /// The input of one pointer: its type, then its pen or touch details in a union as wide as the touch details, 144
    /// bytes, which this file fills for a pen only.
    /// </summary>
    [StructLayout(LayoutKind.Explicit, Size = 8 + 144)]
    private struct PointerTypeInfo
    {
        [FieldOffset(0)] public int Type;
        [FieldOffset(8)] public PointerPenInfo Pen;
    }
}
