namespace UsbBridge.Desktop.Models;

/// <summary>
/// User-editable per-game settings. Values are configuration only; they do not
/// imply that a target game accepts injected or captured input.
/// </summary>
public sealed record GameProfile
{
    public string Id { get; init; } = "default";
    public string Name { get; init; } = "Default";
    public double MouseSensitivityX { get; init; } = 1.0;
    public double MouseSensitivityY { get; init; } = 1.0;
    public bool InvertMouseY { get; init; }
    public bool EnableMouseLook { get; init; }
    public Dictionary<string, string> KeyBindings { get; init; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["W"] = "MoveForward",
        ["A"] = "MoveLeft",
        ["S"] = "MoveBackward",
        ["D"] = "MoveRight",
        ["SPACE"] = "Jump",
        ["LEFTSHIFT"] = "Sprint"
    };

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id))
            throw new InvalidOperationException("Profile ID is required.");
        if (string.IsNullOrWhiteSpace(Name))
            throw new InvalidOperationException("Profile name is required.");
        if (!double.IsFinite(MouseSensitivityX) || MouseSensitivityX is < 0.05 or > 10)
            throw new InvalidOperationException("Horizontal sensitivity must be between 0.05 and 10.");
        if (!double.IsFinite(MouseSensitivityY) || MouseSensitivityY is < 0.05 or > 10)
            throw new InvalidOperationException("Vertical sensitivity must be between 0.05 and 10.");
    }
}
