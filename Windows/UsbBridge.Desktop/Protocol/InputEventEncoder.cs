using System.Text.Json;
using UsbBridge.Desktop.Models;

namespace UsbBridge.Desktop.Protocol;

/// <summary>Converts typed local input events into protocol v1 envelopes.</summary>
public static class InputEventEncoder
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static ProtocolEnvelope Encode(BridgeInputEvent inputEvent, GameProfile? profile = null)
    {
        ArgumentNullException.ThrowIfNull(inputEvent);
        profile?.Validate();

        return inputEvent switch
        {
            BridgeInputEvent.Key key => EncodeKey(key, profile),
            BridgeInputEvent.MouseMove move => Create("mouse_move", move, new
            {
                deltaX = move.DeltaX * (profile?.MouseSensitivityX ?? 1.0),
                deltaY = move.DeltaY * (profile?.MouseSensitivityY ?? 1.0) * (profile?.InvertMouseY == true ? -1 : 1)
            }),
            BridgeInputEvent.MouseButton button => Create("mouse_button", button, new
            {
                button = button.Button,
                isDown = button.IsDown
            }),
            BridgeInputEvent.MouseWheel wheel => Create("mouse_wheel", wheel, new
            {
                delta = wheel.Delta
            }),
            BridgeInputEvent.ReleaseAll release => Create("release_all", release, new { }),
            _ => throw new NotSupportedException($"Unsupported input event type: {inputEvent.GetType().Name}")
        };
    }

    private static ProtocolEnvelope EncodeKey(BridgeInputEvent.Key key, GameProfile? profile)
    {
        var name = KeyName(key.Code);
        string? action = null;
        if (profile is not null) profile.KeyBindings.TryGetValue(name, out action);
        return Create("key", key, new
        {
            code = key.Code,
            key = name,
            action,
            isDown = key.IsDown,
            modifiers = key.Modifiers
        });
    }

    private static string KeyName(ushort code)
    {
        if (code is >= 0x41 and <= 0x5A) return ((char)code).ToString();
        if (code is >= 0x30 and <= 0x39) return ((char)code).ToString();
        return code switch
        {
            0x08 => "BACKSPACE",
            0x09 => "TAB",
            0x0D => "ENTER",
            0x10 or 0xA0 or 0xA1 => "LEFTSHIFT",
            0x11 or 0xA2 or 0xA3 => "LEFTCTRL",
            0x12 or 0xA4 or 0xA5 => "LEFTALT",
            0x1B => "ESCAPE",
            0x20 => "SPACE",
            0x25 => "LEFT",
            0x26 => "UP",
            0x27 => "RIGHT",
            0x28 => "DOWN",
            _ => $"VK_{code:X2}"
        };
    }

    private static ProtocolEnvelope Create<T>(string type, BridgeInputEvent source, T payload) =>
        new(1, type, source.Sequence, source.TimestampMicros,
            JsonSerializer.SerializeToElement(payload, Options));
}
