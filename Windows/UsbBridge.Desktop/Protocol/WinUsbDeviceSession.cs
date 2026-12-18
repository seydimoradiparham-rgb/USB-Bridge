using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace UsbBridge.Desktop.Protocol;

/// <summary>
/// Opens a device path already known to use WinUSB and initializes its default
/// interface. Device discovery and driver installation are intentionally separate.
/// </summary>
public sealed class WinUsbDeviceSession : IDisposable
{
    private readonly SafeFileHandle _deviceHandle;
    private IntPtr _interfaceHandle;
    private bool _disposed;

    private WinUsbDeviceSession(SafeFileHandle deviceHandle, IntPtr interfaceHandle)
    {
        _deviceHandle = deviceHandle;
        _interfaceHandle = interfaceHandle;
        ControlChannel = new WinUsbControlChannel(interfaceHandle);
    }

    public WinUsbControlChannel ControlChannel { get; }

    internal IntPtr InterfaceHandle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _interfaceHandle;
        }
    }

    internal void AbortPipe(byte pipeId)
    {
        if (_disposed || _interfaceHandle == IntPtr.Zero) return;
        if (!WinUsbAbortPipe(_interfaceHandle, pipeId))
        {
            var error = Marshal.GetLastWin32Error();
            if (error != 1167) throw new Win32Exception(error, "Could not abort the USB endpoint.");
        }
    }

    public WinUsbBulkStream OpenBulkStream()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!WinUsbQueryInterfaceSettings(_interfaceHandle, 0, out var descriptor))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not query the USB interface descriptor.");

        byte? inputPipe = null;
        byte? outputPipe = null;
        for (byte index = 0; index < descriptor.EndpointCount; index++)
        {
            if (!WinUsbQueryPipe(_interfaceHandle, 0, index, out var pipe))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not query a USB endpoint.");
            if (pipe.PipeType != 2) continue;
            if ((pipe.PipeId & 0x80) != 0) inputPipe ??= pipe.PipeId;
            else outputPipe ??= pipe.PipeId;
        }

        if (inputPipe is null || outputPipe is null)
            throw new NotSupportedException("The selected USB interface does not expose a bulk IN and bulk OUT endpoint.");
        return new WinUsbBulkStream(this, inputPipe.Value, outputPipe.Value);
    }

    public static WinUsbDeviceSession Open(string deviceInterfacePath)
    {
        if (string.IsNullOrWhiteSpace(deviceInterfacePath))
            throw new ArgumentException("A USB device interface path is required.", nameof(deviceInterfacePath));

        var device = CreateFile(deviceInterfacePath, GenericRead | GenericWrite,
            ShareRead | ShareWrite, IntPtr.Zero, OpenExisting, FileFlagOverlapped, IntPtr.Zero);
        if (device.IsInvalid)
        {
            var error = Marshal.GetLastWin32Error();
            device.Dispose();
            throw new Win32Exception(error, "Could not open the WinUSB device interface.");
        }

        if (!WinUsbInitialize(device, out var interfaceHandle))
        {
            var error = Marshal.GetLastWin32Error();
            device.Dispose();
            throw new Win32Exception(error,
                $"WinUsb_Initialize failed with Win32 error {error} (0x{error:X8}) for interface: {deviceInterfacePath}");
        }

        return new WinUsbDeviceSession(device, interfaceHandle);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        var handle = _interfaceHandle;
        _interfaceHandle = IntPtr.Zero;
        if (handle != IntPtr.Zero) WinUsbFree(handle);
        _deviceHandle.Dispose();
    }

    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint ShareRead = 0x00000001;
    private const uint ShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private const uint FileFlagOverlapped = 0x40000000;

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes,
        uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("winusb.dll", EntryPoint = "WinUsb_Initialize", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsbInitialize(SafeFileHandle deviceHandle, out IntPtr interfaceHandle);

    [StructLayout(LayoutKind.Sequential)]
    private struct UsbInterfaceDescriptor
    {
        public byte Length;
        public byte DescriptorType;
        public byte InterfaceNumber;
        public byte AlternateSetting;
        public byte EndpointCount;
        public byte InterfaceClass;
        public byte InterfaceSubClass;
        public byte InterfaceProtocol;
        public byte InterfaceIndex;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinUsbPipeInformation
    {
        public int PipeType;
        public byte PipeId;
        public ushort MaximumPacketSize;
        public byte Interval;
    }

    [DllImport("winusb.dll", EntryPoint = "WinUsb_QueryInterfaceSettings", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsbQueryInterfaceSettings(IntPtr interfaceHandle, byte alternateSetting, out UsbInterfaceDescriptor descriptor);

    [DllImport("winusb.dll", EntryPoint = "WinUsb_QueryPipe", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsbQueryPipe(IntPtr interfaceHandle, byte alternateSetting, byte pipeIndex, out WinUsbPipeInformation pipeInformation);

    [DllImport("winusb.dll", EntryPoint = "WinUsb_AbortPipe", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsbAbortPipe(IntPtr interfaceHandle, byte pipeId);

    [DllImport("winusb.dll", EntryPoint = "WinUsb_Free", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsbFree(IntPtr interfaceHandle);
}
