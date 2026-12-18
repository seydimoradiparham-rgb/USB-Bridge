using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace UsbBridge.Desktop.Protocol;

/// <summary>
/// WinUSB control transfers using an overlapped device handle. Samsung's ADB
/// interface driver expects the file handle to be opened for overlapped I/O.
/// </summary>
public sealed class WinUsbControlChannel : IAoaControlChannel
{
    private readonly IntPtr _interfaceHandle;

    public WinUsbControlChannel(IntPtr initializedInterfaceHandle)
    {
        if (initializedInterfaceHandle == IntPtr.Zero)
            throw new ArgumentException("A valid initialized WinUSB interface handle is required.", nameof(initializedInterfaceHandle));
        _interfaceHandle = initializedInterfaceHandle;
    }

    public ValueTask<int> ControlTransferAsync(
        byte requestType,
        byte request,
        ushort value,
        ushort index,
        Memory<byte> data,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (data.Length > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(data), "USB control payload exceeds wLength.");

        var setup = new WinUsbSetupPacket
        {
            RequestType = requestType,
            Request = request,
            Value = value,
            Index = index,
            Length = (ushort)data.Length
        };

        // Keep both the transfer buffer and OVERLAPPED structure pinned in
        // unmanaged memory until WinUSB reports completion.
        var bufferSize = Math.Max(1, data.Length);
        var buffer = Marshal.AllocHGlobal(bufferSize);
        var overlappedMemory = Marshal.AllocHGlobal(Marshal.SizeOf<NativeOverlapped>());
        var eventHandle = CreateEvent(IntPtr.Zero, true, false, null);
        if (eventHandle == IntPtr.Zero)
        {
            Marshal.FreeHGlobal(overlappedMemory);
            Marshal.FreeHGlobal(buffer);
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not create the USB transfer event.");
        }

        try
        {
            if (data.Length > 0)
            {
                var bytes = data.ToArray();
                Marshal.Copy(bytes, 0, buffer, bytes.Length);
            }

            var overlapped = new NativeOverlapped { EventHandle = eventHandle };
            Marshal.StructureToPtr(overlapped, overlappedMemory, false);

            var completed = WinUsbControlTransfer(_interfaceHandle, setup, buffer,
                (uint)data.Length, out var transferred, overlappedMemory);

            if (!completed)
            {
                var error = Marshal.GetLastWin32Error();
                if (error != ErrorIoPending)
                    throw new Win32Exception(error, "WinUSB control transfer failed.");

                if (!WinUsbGetOverlappedResult(_interfaceHandle, overlappedMemory,
                        out transferred, true))
                    throw new Win32Exception(Marshal.GetLastWin32Error(),
                        "Overlapped WinUSB control transfer did not complete.");
            }

            if (transferred > data.Length)
                throw new IOException("WinUSB reported more transferred bytes than the supplied buffer.");

            if (transferred > 0)
            {
                var bytes = new byte[transferred];
                Marshal.Copy(buffer, bytes, 0, (int)transferred);
                bytes.AsSpan().CopyTo(data.Span);
            }

            return ValueTask.FromResult((int)transferred);
        }
        finally
        {
            CloseHandle(eventHandle);
            Marshal.FreeHGlobal(overlappedMemory);
            Marshal.FreeHGlobal(buffer);
        }
    }

    private const int ErrorIoPending = 997;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct WinUsbSetupPacket
    {
        public byte RequestType;
        public byte Request;
        public ushort Value;
        public ushort Index;
        public ushort Length;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeOverlapped
    {
        public IntPtr Internal;
        public IntPtr InternalHigh;
        public uint Offset;
        public uint OffsetHigh;
        public IntPtr EventHandle;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateEventW", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateEvent(IntPtr securityAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool manualReset,
        [MarshalAs(UnmanagedType.Bool)] bool initialState,
        string? name);

    [DllImport("kernel32.dll", EntryPoint = "CloseHandle", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("winusb.dll", EntryPoint = "WinUsb_ControlTransfer", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsbControlTransfer(
        IntPtr interfaceHandle,
        WinUsbSetupPacket setupPacket,
        IntPtr buffer,
        uint bufferLength,
        out uint lengthTransferred,
        IntPtr overlapped);

    [DllImport("winusb.dll", EntryPoint = "WinUsb_GetOverlappedResult", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsbGetOverlappedResult(
        IntPtr interfaceHandle,
        IntPtr overlapped,
        out uint lengthTransferred,
        [MarshalAs(UnmanagedType.Bool)] bool wait);
}
