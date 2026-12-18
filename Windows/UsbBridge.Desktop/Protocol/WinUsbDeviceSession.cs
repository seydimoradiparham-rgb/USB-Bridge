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

    public static WinUsbDeviceSession Open(string deviceInterfacePath)
    {
        if (string.IsNullOrWhiteSpace(deviceInterfacePath))
            throw new ArgumentException("A USB device interface path is required.", nameof(deviceInterfacePath));

        var device = CreateFile(deviceInterfacePath, GenericRead | GenericWrite,
            ShareRead | ShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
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
            throw new Win32Exception(error, "WinUsb_Initialize failed. Check that the device is bound to WinUSB.");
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

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes,
        uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("winusb.dll", EntryPoint = "WinUsb_Initialize", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsbInitialize(SafeFileHandle deviceHandle, out IntPtr interfaceHandle);

    [DllImport("winusb.dll", EntryPoint = "WinUsb_Free", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsbFree(IntPtr interfaceHandle);
}
