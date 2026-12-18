namespace UsbBridge.Desktop.Models;

/// <summary>
/// Platform-neutral input event model. USB framing/serialization is deliberately
/// kept separate so the transport can be tested independently from input capture.
/// </summary>
public abstract record BridgeInputEvent(long Sequence, long TimestampMicros)
{
    public sealed record Key(long Sequence, long TimestampMicros, ushort Code, bool IsDown, byte Modifiers = 0)
        : BridgeInputEvent(Sequence, TimestampMicros);

    public sealed record MouseMove(long Sequence, long TimestampMicros, double DeltaX, double DeltaY)
        : BridgeInputEvent(Sequence, TimestampMicros);

    public sealed record MouseButton(long Sequence, long TimestampMicros, byte Button, bool IsDown)
        : BridgeInputEvent(Sequence, TimestampMicros);

    public sealed record MouseWheel(long Sequence, long TimestampMicros, double Delta)
        : BridgeInputEvent(Sequence, TimestampMicros);

    public sealed record ReleaseAll(long Sequence, long TimestampMicros)
        : BridgeInputEvent(Sequence, TimestampMicros);
}
