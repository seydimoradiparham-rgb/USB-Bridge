using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace UsbBridge.Desktop.Input;

/// <summary>
/// Foreground-only Raw Input capture. It does not install global hooks and
/// receives events only while this app owns the foreground window.
/// </summary>
public sealed class RawInputCapture : IDisposable
{
    private const int WmInput = 0x00FF;
    private const uint RidInput = 0x10000003;
    private const uint RidiInput = 0x10000003;
    private const uint RidevRemove = 0x00000001;
    private const uint RimTypeMouse = 0;
    private const uint RimTypeKeyboard = 1;
    private HwndSource? _source;
    private bool _running;

    public event Action<string>? EventReceived;
    public bool IsRunning => _running;

    public bool Start(IntPtr hwnd)
    {
        if (_running) return true;
        _source = HwndSource.FromHwnd(hwnd);
        if (_source is null) return false;

        var devices = new[]
        {
            new RawInputDevice { UsagePage = 0x01, Usage = 0x02, Flags = 0, Target = hwnd },
            new RawInputDevice { UsagePage = 0x01, Usage = 0x06, Flags = 0, Target = hwnd }
        };

        if (!RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RawInputDevice>()))
            return false;

        _source.AddHook(WindowHook);
        _running = true;
        EventReceived?.Invoke("Capture started · foreground only");
        return true;
    }

    public void Stop()
    {
        if (!_running) return;
        _source?.RemoveHook(WindowHook);
        var devices = new[]
        {
            new RawInputDevice { UsagePage = 0x01, Usage = 0x02, Flags = RidevRemove, Target = IntPtr.Zero },
            new RawInputDevice { UsagePage = 0x01, Usage = 0x06, Flags = RidevRemove, Target = IntPtr.Zero }
        };
        RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RawInputDevice>());
        _running = false;
        EventReceived?.Invoke("Capture stopped");
    }

    private IntPtr WindowHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmInput && _running)
        {
            ReadInput(lParam);
            handled = false;
        }
        return IntPtr.Zero;
    }

    private void ReadInput(IntPtr rawHandle)
    {
        uint size = 0;
        var headerSize = (uint)Marshal.SizeOf<RawInputHeader>();
        if (GetRawInputData(rawHandle, RidInput, IntPtr.Zero, ref size, headerSize) == uint.MaxValue || size == 0)
            return;

        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(rawHandle, RidInput, buffer, ref size, headerSize) == uint.MaxValue)
                return;

            var header = Marshal.PtrToStructure<RawInputHeader>(buffer);
            var data = IntPtr.Add(buffer, (int)headerSize);
            if (header.Type == RimTypeMouse)
            {
                var x = Marshal.ReadInt32(data, 12);
                var y = Marshal.ReadInt32(data, 16);
                if (x != 0 || y != 0) EventReceived?.Invoke($"MOUSE ΔX {x:+#;-#;0}  ΔY {y:+#;-#;0}");

                var flags = (ushort)Marshal.ReadInt16(data, 4);
                ReportButton(flags, 0x0001, "Left", true);
                ReportButton(flags, 0x0002, "Left", false);
                ReportButton(flags, 0x0004, "Right", true);
                ReportButton(flags, 0x0008, "Right", false);
                ReportButton(flags, 0x0010, "Middle", true);
                ReportButton(flags, 0x0020, "Middle", false);
                if ((flags & 0x0400) != 0)
                {
                    var wheel = Marshal.ReadInt16(data, 6);
                    EventReceived?.Invoke($"WHEEL {wheel}");
                }
            }
            else if (header.Type == RimTypeKeyboard)
            {
                var virtualKey = (ushort)Marshal.ReadInt16(data, 6);
                var message = unchecked((uint)Marshal.ReadInt32(data, 8));
                var down = message is 0x0100 or 0x0104;
                var up = message is 0x0101 or 0x0105;
                if (down || up) EventReceived?.Invoke($"KEY 0x{virtualKey:X2} {(down ? "DOWN" : "UP")}");
            }
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    private void ReportButton(ushort flags, ushort mask, string name, bool down)
    {
        if ((flags & mask) != 0) EventReceived?.Invoke($"MOUSE {name} {(down ? "DOWN" : "UP")}");
    }

    public void Dispose() => Stop();

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputHeader
    {
        public uint Type;
        public uint Size;
        public IntPtr Device;
        public IntPtr WParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices(RawInputDevice[] devices, uint count, uint size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputData(IntPtr rawInput, uint command, IntPtr data, ref uint size, uint headerSize);
}
