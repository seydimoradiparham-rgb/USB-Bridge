using System.Text.Json;
using UsbBridge.Desktop.Models;

namespace UsbBridge.Desktop.Protocol;

/// <summary>Converts strongly typed local input events into protocol v1 envelopes.</summary>
public static class InputEventEncoder
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static ProtocolEnvelope Encode(BridgeInputEvent inputEvent)
    {
        ArgumentNullException.ThrowIfNull(inputEvent);

        return inputEvent switch
        {
            BridgeInputEvent.Key key => Create("key", key, new
            {
                code = key.Code,
                isDown = key.IsDown,
                modifiers = key.Modifiers
            }),
            BridgeInputEvent.MouseMove move => Create("mouse_move", move, new
            {
                deltaX = move.DeltaX,
                deltaY = move.DeltaY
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

    private static ProtocolEnvelope Create<T>(string type, BridgeInputEvent source, T payload) =>
        new(1, type, source.Sequence, source.TimestampMicros,
            JsonSerializer.SerializeToElement(payload, Options));
}
