using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace UsbBridge.Desktop.Protocol;

public sealed record UsbInterfacePath(string DevicePath, ushort? VendorId, ushort? ProductId)
{
    public string DisplayName => $"VID:{(VendorId?.ToString("X4") ?? "????")}  PID:{(ProductId?.ToString("X4") ?? "????")}  ·  {DevicePath}";
}

/// <summary>
/// Enumerates WinUSB interface paths for both the Samsung ADB interface and
/// generic WinUSB-bound USB devices. The generic GUID is needed because the
/// phone changes USB identity after AOA negotiation.
/// </summary>
public static class WinUsbDeviceEnumerator
{
    private static readonly Guid[] InterfaceGuids =
    {
        new("F72FE0D4-CBCB-407D-8814-9ED673D0DD6B"), // Samsung ADB WinUSB
        new("A5DCBF10-6530-11D2-901F-00C04FB951ED")  // generic USB device interface
    };

    private const uint DigcfPresent = 0x00000002;
    private const uint DigcfDeviceInterface = 0x00000010;
    private static readonly Regex VidPidPattern = new(
        @"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static IReadOnlyList<UsbInterfacePath> EnumeratePresentUsbInterfaces(bool includeGenericUsbInterfaces = true)
    {
        var result = new Dictionary<string, UsbInterfacePath>(StringComparer.OrdinalIgnoreCase);
        var interfaceGuids = includeGenericUsbInterfaces ? InterfaceGuids : new[] { InterfaceGuids[0] };
        foreach (var interfaceGuidValue in interfaceGuids)
        {
            var interfaceGuid = interfaceGuidValue;
            var infoSet = SetupDiGetClassDevs(ref interfaceGuid, IntPtr.Zero, IntPtr.Zero,
                DigcfPresent | DigcfDeviceInterface);
            if (infoSet == new IntPtr(-1))
            {
                var error = Marshal.GetLastWin32Error();
                if (error == 0x00000005) continue; // Access denied for this interface class.
                throw new Win32Exception(error, $"Could not enumerate USB interface class {interfaceGuidValue}.");
            }

            try
            {
                for (uint index = 0; ; index++)
                {
                    var interfaceData = new DeviceInterfaceData { Size = Marshal.SizeOf<DeviceInterfaceData>() };
                    var currentGuid = interfaceGuidValue;
                    if (!SetupDiEnumDeviceInterfaces(infoSet, IntPtr.Zero, ref currentGuid, index, ref interfaceData))
                    {
                        var error = Marshal.GetLastWin32Error();
                        if (error != 0x00000103) // ERROR_NO_MORE_ITEMS
                            throw new Win32Exception(error, "USB interface enumeration failed.");
                        break;
                    }

                    _ = SetupDiGetDeviceInterfaceDetail(infoSet, ref interfaceData, IntPtr.Zero, 0,
                        out var requiredSize, IntPtr.Zero);
                    if (requiredSize < 6) continue;

                    var detailBuffer = Marshal.AllocHGlobal((int)requiredSize);
                    try
                    {
                        Marshal.WriteInt32(detailBuffer, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(infoSet, ref interfaceData, detailBuffer,
                                requiredSize, out _, IntPtr.Zero))
                            continue;

                        var devicePath = Marshal.PtrToStringUni(IntPtr.Add(detailBuffer, 4));
                        if (string.IsNullOrWhiteSpace(devicePath) || result.ContainsKey(devicePath)) continue;

                        ushort? vid = null;
                        ushort? pid = null;
                        var match = VidPidPattern.Match(devicePath);
                        if (match.Success)
                        {
                            vid = Convert.ToUInt16(match.Groups[1].Value, 16);
                            pid = Convert.ToUInt16(match.Groups[2].Value, 16);
                        }

                        result.Add(devicePath, new UsbInterfacePath(devicePath, vid, pid));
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
        }

        return new List<UsbInterfacePath>(result.Values);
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
