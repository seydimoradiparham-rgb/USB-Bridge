using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace UsbBridge.Desktop.Protocol;

/// <summary>
/// WinUSB control-transfer adapter for an already initialized WinUSB interface.
/// Device enumeration, driver binding, and WinUsb_Initialize are intentionally
/// separate responsibilities.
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

        var buffer = data.ToArray();
        var setup = new WinUsbSetupPacket
        {
            RequestType = requestType,
            Request = request,
            Value = value,
            Index = index,
            Length = (ushort)buffer.Length
        };

        if (!WinUsbControlTransfer(_interfaceHandle, setup, buffer, (uint)buffer.Length,
                out var transferred, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "WinUSB control transfer failed.");

        if (transferred > buffer.Length)
            throw new IOException("WinUSB reported more transferred bytes than the supplied buffer.");

        buffer.AsSpan(0, (int)transferred).CopyTo(data.Span);
        return ValueTask.FromResult((int)transferred);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct WinUsbSetupPacket
    {
        public byte RequestType;
        public byte Request;
        public ushort Value;
        public ushort Index;
        public ushort Length;
    }

    [DllImport("winusb.dll", EntryPoint = "WinUsb_ControlTransfer", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsbControlTransfer(
        IntPtr interfaceHandle,
        WinUsbSetupPacket setupPacket,
        [In, Out] byte[] buffer,
        uint bufferLength,
        out uint lengthTransferred,
        IntPtr overlapped);
}
