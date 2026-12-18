using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace UsbBridge.Desktop.Protocol;

public sealed record UsbInterfacePath(string DevicePath, ushort? VendorId, ushort? ProductId)
{
    public string DisplayName => $"VID:{(VendorId?.ToString("X4") ?? "????")}  PID:{(ProductId?.ToString("X4") ?? "????")}  ·  {DevicePath}";
}

/// <summary>
/// Enumerates present USB device interface paths. A returned path is not proof
/// that WinUSB is bound; WinUsbDeviceSession.Open performs that validation.
/// </summary>
public static class WinUsbDeviceEnumerator
{
    // Samsung ADB WinUSB interface GUID registered by oem71.inf (DeviceInterfaceGUIDs).
    // The generic USB device GUID also returns composite/MTP/modem paths,
    // which are not WinUSB interfaces and cause WinUsb_Initialize to fail.
    private static readonly Guid UsbDeviceInterface = new("F72FE0D4-CBCB-407D-8814-9ED673D0DD6B");
    private const uint DigcfPresent = 0x00000002;
    private const uint DigcfDeviceInterface = 0x00000010;
    private static readonly Regex VidPidPattern = new(
        @"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static IReadOnlyList<UsbInterfacePath> EnumeratePresentUsbInterfaces()
    {
        var result = new List<UsbInterfacePath>();
        var classGuid = UsbDeviceInterface;
        var infoSet = SetupDiGetClassDevs(ref classGuid, IntPtr.Zero, IntPtr.Zero,
            DigcfPresent | DigcfDeviceInterface);
        if (infoSet == new IntPtr(-1))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),
                "Could not enumerate USB device interfaces.");

        try
        {
            for (uint index = 0; ; index++)
            {
                var interfaceData = new DeviceInterfaceData { Size = Marshal.SizeOf<DeviceInterfaceData>() };
                var interfaceGuid = UsbDeviceInterface;
                if (!SetupDiEnumDeviceInterfaces(infoSet, IntPtr.Zero, ref interfaceGuid, index, ref interfaceData))
                    break;

                _ = SetupDiGetDeviceInterfaceDetail(infoSet, ref interfaceData, IntPtr.Zero, 0,
                    out var requiredSize, IntPtr.Zero);
                if (requiredSize == 0) continue;

                var detailBuffer = Marshal.AllocHGlobal((int)requiredSize);
                try
                {
                    Marshal.WriteInt32(detailBuffer, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetail(infoSet, ref interfaceData, detailBuffer,
                            requiredSize, out _, IntPtr.Zero))
                        continue;

                    var path = Marshal.PtrToStringUni(IntPtr.Add(detailBuffer, 4));
                    if (string.IsNullOrWhiteSpace(path)) continue;

                    ushort? vid = null;
                    ushort? pid = null;
                    var match = VidPidPattern.Match(path);
                    if (match.Success)
                    {
                        vid = Convert.ToUInt16(match.Groups[1].Value, 16);
                        pid = Convert.ToUInt16(match.Groups[2].Value, 16);
                    }
                    result.Add(new UsbInterfacePath(path, vid, pid));
                }
                finally
                {
                    Marshal.FreeHGlobal(detailBuffer);
                }
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(infoSet);
        }

        return result;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceInterfaceData
    {
        public int Size;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(
        ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiEnumDeviceInterfaces", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiEnumDeviceInterfaces(
        IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid,
        uint memberIndex, ref DeviceInterfaceData deviceInterfaceData);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(
        IntPtr deviceInfoSet, ref DeviceInterfaceData deviceInterfaceData,
        IntPtr deviceInterfaceDetailData, uint deviceInterfaceDetailDataSize,
        out uint requiredSize, IntPtr deviceInfoData);

    [DllImport("setupapi.dll", EntryPoint = "SetupDiDestroyDeviceInfoList", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);
}
