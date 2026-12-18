using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UsbBridge.Desktop.Models;

namespace UsbBridge.Desktop.Protocol;

/// <summary>
/// Exposes the Windows keyboard and relative mouse as standard HID devices
/// through Android Open Accessory 2.0. Android routes these reports through
/// its normal input stack, so they are not confined to the companion app.
/// </summary>
public sealed class AoaHidController : IAsyncDisposable
{
    private const byte RegisterHid = 54;
    private const byte UnregisterHid = 55;
    private const byte SetHidReportDescriptor = 56;
    private const byte SendHidEvent = 57;
    private const byte VendorDeviceOut = 0x40;
    private const ushort KeyboardId = 1;
    private const ushort MouseId = 2;
    private const int DescriptorChunkSize = 64;

    // Standard boot-compatible 6-key rollover keyboard report. This avoids
    // malformed fractional-byte NKRO report sizes on Android HID parsers.
    private static readonly byte[] KeyboardDescriptor =
    {
        0x05,0x01,0x09,0x06,0xA1,0x01,0x05,0x07,
        0x19,0xE0,0x29,0xE7,0x15,0x00,0x25,0x01,
        0x75,0x01,0x95,0x08,0x81,0x02,
        0x95,0x01,0x75,0x08,0x81,0x01,
        0x95,0x06,0x75,0x08,0x15,0x00,0x25,0x65,
        0x05,0x07,0x19,0x00,0x29,0x65,0x81,0x00,
        0xC0
    };

    private static readonly byte[] MouseDescriptor =
    {
        0x05,0x01,0x09,0x02,0xA1,0x01,0x09,0x01,0xA1,0x00,
        0x05,0x09,0x19,0x01,0x29,0x05,0x15,0x00,0x25,0x01,
        0x95,0x05,0x75,0x01,0x81,0x02,0x95,0x01,0x75,0x03,
        0x81,0x01,0x05,0x01,0x09,0x30,0x09,0x31,0x09,0x38,
        0x15,0x81,0x25,0x7F,0x75,0x08,0x95,0x03,0x81,0x06,
        0xC0,0xC0
    };

    private readonly IAoaControlChannel _control;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly HashSet<byte> _pressedKeys = new();
    private byte _modifiers;
    private byte _mouseButtons;
    private bool _keyboardRegistered;
    private bool _mouseRegistered;
    private bool _disposed;

    public AoaHidController(IAoaControlChannel control) =>
        _control = control ?? throw new ArgumentNullException(nameof(control));

    public async Task RegisterAsync(int protocolVersion, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (protocolVersion < 2)
            throw new NotSupportedException("This Android device reports AOA protocol v1. AOA HID requires protocol v2 or newer.");

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await RegisterOneAsync(KeyboardId, KeyboardDescriptor, cancellationToken).ConfigureAwait(false);
            _keyboardRegistered = true;
            await RegisterOneAsync(MouseId, MouseDescriptor, cancellationToken).ConfigureAwait(false);
            _mouseRegistered = true;
        }
        catch
        {
            if (_keyboardRegistered)
            {
                try { await UnregisterOneAsync(KeyboardId, cancellationToken).ConfigureAwait(false); }
                catch { }
                _keyboardRegistered = false;
            }
            throw;
        }
        finally { _gate.Release(); }
    }

    private async Task RegisterOneAsync(ushort id, byte[] descriptor, CancellationToken cancellationToken)
    {
        await _control.ControlTransferAsync(VendorDeviceOut, RegisterHid, id,
            (ushort)descriptor.Length, Memory<byte>.Empty, cancellationToken).ConfigureAwait(false);
        try
        {
            for (var offset = 0; offset < descriptor.Length; offset += DescriptorChunkSize)
            {
                var count = Math.Min(DescriptorChunkSize, descriptor.Length - offset);
                var chunk = new byte[count];
                Array.Copy(descriptor, offset, chunk, 0, count);
                var sent = await _control.ControlTransferAsync(VendorDeviceOut, SetHidReportDescriptor,
                    id, (ushort)offset, chunk, cancellationToken).ConfigureAwait(false);
                if (sent != count)
                    throw new InvalidOperationException($"AOA HID descriptor transfer incomplete ({sent}/{count}).");
            }
        }
        catch
        {
            try { await UnregisterOneAsync(id, CancellationToken.None).ConfigureAwait(false); }
            catch { }
            throw;
        }
    }

    public async Task SendAsync(BridgeInputEvent inputEvent, GameProfile? profile = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inputEvent);
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            switch (inputEvent)
            {
                case BridgeInputEvent.Key key:
                    UpdateKeyboard(key);
                    await SendReportAsync(KeyboardId, BuildKeyboardReport(), cancellationToken).ConfigureAwait(false);
                    break;
                case BridgeInputEvent.MouseButton button:
                    UpdateMouseButton(button);
                    await SendReportAsync(MouseId, BuildMouseReport(0, 0, 0), cancellationToken).ConfigureAwait(false);
                    break;
                case BridgeInputEvent.MouseMove move:
                    var dx = move.DeltaX * (profile?.MouseSensitivityX ?? 1.0);
                    var dy = move.DeltaY * (profile?.MouseSensitivityY ?? 1.0) * (profile?.InvertMouseY == true ? -1 : 1);
                    await SendRelativeMotionAsync(dx, dy, 0, cancellationToken).ConfigureAwait(false);
                    break;
                case BridgeInputEvent.MouseWheel wheel:
                    await SendRelativeMotionAsync(0, 0, wheel.Delta, cancellationToken).ConfigureAwait(false);
                    break;
                case BridgeInputEvent.ReleaseAll:
                    _pressedKeys.Clear();
                    _modifiers = 0;
                    _mouseButtons = 0;
                    await SendReportAsync(KeyboardId, BuildKeyboardReport(), cancellationToken).ConfigureAwait(false);
                    await SendReportAsync(MouseId, BuildMouseReport(0, 0, 0), cancellationToken).ConfigureAwait(false);
                    break;
            }
        }
        finally { _gate.Release(); }
    }

    private async Task SendRelativeMotionAsync(double dx, double dy, double wheel, CancellationToken cancellationToken)
    {
        var x = (int)Math.Round(dx);
        var y = (int)Math.Round(dy);
        var w = (int)Math.Round(wheel);
        do
        {
            var sx = Math.Clamp(x, -127, 127);
            var sy = Math.Clamp(y, -127, 127);
            var sw = Math.Clamp(w, -127, 127);
            await SendReportAsync(MouseId, BuildMouseReport((sbyte)sx, (sbyte)sy, (sbyte)sw), cancellationToken).ConfigureAwait(false);
            x -= sx; y -= sy; w -= sw;
        } while (x != 0 || y != 0 || w != 0);
    }

    private void UpdateKeyboard(BridgeInputEvent.Key key)
    {
        var vk = key.Code;
        var modifier = ModifierBit(vk);
        if (modifier != 0)
        {
            if (key.IsDown) _modifiers |= modifier;
            else _modifiers &= (byte)~modifier;
            return;
        }

        var usage = ToHidUsage(vk);
        if (usage == 0) return;
        if (key.IsDown) _pressedKeys.Add(usage);
        else _pressedKeys.Remove(usage);
    }

    private void UpdateMouseButton(BridgeInputEvent.MouseButton button)
    {
        var bit = button.Button switch { 1 => 1, 2 => 2, 3 => 4, 4 => 8, 5 => 16, _ => 0 };
        if (button.IsDown) _mouseButtons |= (byte)bit;
        else _mouseButtons &= (byte)~bit;
    }

    private byte[] BuildKeyboardReport()
    {
        // USB boot keyboard format: modifiers, reserved byte, six key usages.
        var report = new byte[8];
        report[0] = _modifiers;
        if (_pressedKeys.Count > 6)
        {
            Array.Fill(report, (byte)0x01, 2, 6); // HID ErrorRollOver
            return report;
        }

        var index = 2;
        foreach (var usage in _pressedKeys.OrderBy(x => x))
            report[index++] = usage;
        return report;
    }

    private byte[] BuildMouseReport(sbyte x, sbyte y, sbyte wheel) =>
        new[] { _mouseButtons, unchecked((byte)x), unchecked((byte)y), unchecked((byte)wheel) };

    private Task SendReportAsync(ushort id, byte[] report, CancellationToken cancellationToken) =>
        SendControlAsync(SendHidEvent, id, 0, report, cancellationToken);

    private async Task SendControlAsync(byte request, ushort value, ushort index, byte[] data, CancellationToken cancellationToken)
    {
        var sent = await _control.ControlTransferAsync(VendorDeviceOut, request, value, index, data, cancellationToken)
            .ConfigureAwait(false);
        if (sent != data.Length)
            throw new InvalidOperationException($"AOA HID request {request} transferred {sent}/{data.Length} bytes.");
    }

    private static byte ModifierBit(ushort vk) => vk switch
    {
        0xA2 or 0x11 => 0x01, 0xA0 or 0x10 => 0x02, 0xA4 or 0x12 => 0x04, 0x5B => 0x08,
        0xA3 => 0x10, 0xA1 => 0x20, 0xA5 => 0x40, 0x5C => 0x80, _ => 0
    };

    private static byte ToHidUsage(ushort vk)
    {
        if (vk is >= 0x41 and <= 0x5A) return (byte)(0x04 + vk - 0x41);
        if (vk is >= 0x31 and <= 0x39) return (byte)(0x1E + vk - 0x31);
        if (vk == 0x30) return 0x27;
        if (vk is >= 0x70 and <= 0x7B) return (byte)(0x3A + vk - 0x70); // F1-F12
        if (vk is >= 0x7C and <= 0x87) return (byte)(0x68 + vk - 0x7C); // F13-F24
        if (vk is >= 0x61 and <= 0x69) return (byte)(0x58 + vk - 0x60); // keypad 1-9
        if (vk == 0x60) return 0x62; // keypad 0
        return vk switch
        {
            0x08 => 0x2A, 0x09 => 0x2B, 0x0D => 0x28, 0x1B => 0x29, 0x20 => 0x2C,
            0x14 => 0x39, 0x2C => 0x46, 0x91 => 0x47, 0x13 => 0x48,
            0x2D => 0x49, 0x24 => 0x4A, 0x21 => 0x4B, 0x2E => 0x4C, 0x23 => 0x4D, 0x22 => 0x4E,
            0x25 => 0x50, 0x26 => 0x52, 0x27 => 0x4F, 0x28 => 0x51,
            0x6A => 0x55, 0x6B => 0x57, 0x6D => 0x56, 0x6E => 0x63, 0x6F => 0x54, 0x6C => 0x85, 0x90 => 0x53,
            0xBA => 0x33, 0xBB => 0x2E, 0xBC => 0x36, 0xBD => 0x2D, 0xBE => 0x37,
            0xBF => 0x38, 0xC0 => 0x35, 0xDB => 0x2F, 0xDC => 0x31, 0xDD => 0x30, 0xDE => 0x34, 0xE2 => 0x64, 0x5D => 0x65, 0xDF => 0x87, 0x0C => 0x5D,
            _ => 0
        };
    }

    private async Task UnregisterOneAsync(ushort id, CancellationToken cancellationToken)
    {
        await _control.ControlTransferAsync(VendorDeviceOut, UnregisterHid, id, 0,
            Memory<byte>.Empty, cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_keyboardRegistered)
            {
                try { await SendReportAsync(KeyboardId, new byte[31], CancellationToken.None).ConfigureAwait(false); }
                catch { }
            }
            if (_mouseRegistered)
            {
                try { await SendReportAsync(MouseId, new byte[4], CancellationToken.None).ConfigureAwait(false); }
                catch { }
            }
            if (_mouseRegistered)
            {
                try { await UnregisterOneAsync(MouseId, CancellationToken.None).ConfigureAwait(false); }
                catch { }
                _mouseRegistered = false;
            }
            if (_keyboardRegistered)
            {
                try { await UnregisterOneAsync(KeyboardId, CancellationToken.None).ConfigureAwait(false); }
                catch { }
                _keyboardRegistered = false;
            }
            _disposed = true;
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
        }
    }
}
