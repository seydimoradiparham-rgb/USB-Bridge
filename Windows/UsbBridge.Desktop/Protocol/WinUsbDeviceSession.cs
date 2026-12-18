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

    public WinUsbControlChannel ControlChannel { get; }\n\n    internal IntPtr InterfaceHandle\n    {\n        get\n        {\n            ObjectDisposedException.ThrowIf(_disposed, this);\n            return _interfaceHandle;\n        }\n    }\n\n    public WinUsbBulkStream OpenBulkStream()\n    {\n        ObjectDisposedException.ThrowIf(_disposed, this);\n        if (!WinUsbQueryInterfaceSettings(_interfaceHandle, 0, out var descriptor))\n            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not query the USB interface descriptor.");\n\n        byte? inputPipe = null;\n        byte? outputPipe = null;\n        for (byte index = 0; index < descriptor.EndpointCount; index++)\n        {\n            if (!WinUsbQueryPipe(_interfaceHandle, 0, index, out var pipe))\n                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not query a USB endpoint.");\n            if (pipe.PipeType != 2) continue;\n            if ((pipe.PipeId & 0x80) != 0) inputPipe ??= pipe.PipeId;\n            else outputPipe ??= pipe.PipeId;\n        }\n\n        if (inputPipe is null || outputPipe is null)\n            throw new NotSupportedException("The selected USB interface does not expose a bulk IN and bulk OUT endpoint.");\n        return new WinUsbBulkStream(this, inputPipe.Value, outputPipe.Value);\n    }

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

    [StructLayout(LayoutKind.Sequential)]\n    private struct UsbInterfaceDescriptor\n    {\n        public byte Length;\n        public byte DescriptorType;\n        public byte InterfaceNumber;\n        public byte AlternateSetting;\n        public byte EndpointCount;\n        public byte InterfaceClass;\n        public byte InterfaceSubClass;\n        public byte InterfaceProtocol;\n        public byte InterfaceIndex;\n    }\n\n    [StructLayout(LayoutKind.Sequential)]\n    private struct WinUsbPipeInformation\n    {\n        public int PipeType;\n        public byte PipeId;\n        public ushort MaximumPacketSize;\n        public byte Interval;\n    }\n\n    [DllImport("winusb.dll", EntryPoint = "WinUsb_QueryInterfaceSettings", SetLastError = true)]\n    [return: MarshalAs(UnmanagedType.Bool)]\n    private static extern bool WinUsbQueryInterfaceSettings(IntPtr interfaceHandle, byte alternateSetting, out UsbInterfaceDescriptor descriptor);\n\n    [DllImport("winusb.dll", EntryPoint = "WinUsb_QueryPipe", SetLastError = true)]\n    [return: MarshalAs(UnmanagedType.Bool)]\n    private static extern bool WinUsbQueryPipe(IntPtr interfaceHandle, byte alternateSetting, byte pipeIndex, out WinUsbPipeInformation pipeInformation);\n\n    [DllImport("winusb.dll", EntryPoint = "WinUsb_Free", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinUsbFree(IntPtr interfaceHandle);
}
