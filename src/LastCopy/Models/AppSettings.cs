namespace LastCopy.Models;

public sealed class AppSettings
{
    public const int MinHistoryLimit = 5;
    public const int MaxHistoryLimit = 50;

    public static readonly string[] HotkeyPresets =
    [
        "Ctrl+Shift+V",
        "Ctrl+Alt+V",
        "Alt+Shift+V",
        "Disabled"
    ];

    public int MaxItems { get; set; } = 15;
    public bool AutoPaste { get; set; } = true;
    public string HotkeyPreset { get; set; } = "Ctrl+Shift+V";
    public bool StartWithWindows { get; set; }

    public void Normalize()
    {
        MaxItems = Math.Clamp(MaxItems, MinHistoryLimit, MaxHistoryLimit);
        if (!HotkeyPresets.Contains(HotkeyPreset, StringComparer.Ordinal))
        {
            HotkeyPreset = "Ctrl+Shift+V";
        }
    }
}
