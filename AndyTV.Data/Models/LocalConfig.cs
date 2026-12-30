namespace AndyTV.Data.Models;

public class LocalConfig
{
    public string ServerUrl { get; set; }
    public string Quality { get; set; }
    public bool DisableHardwareAcceleration { get; set; }
    // VLC vout module (e.g. "glwin32"); null = automatic.
    public string VideoOutput { get; set; }
    public int? NetworkBufferMilliseconds { get; set; }
    public SleepAction SleepAction { get; set; }

    // The AI that looks for commercials, by its name in the menu. Null = the Herrick.AI config (its ai.json) below, or the
    // default when that's null too. The prompt is what it's asked; null = the default.
    public string AiModel { get; set; }
    public string AiConfig { get; set; }
    public string CommercialPrompt { get; set; }
}

public enum SleepAction
{
    CloseApp,
    StopPlayback,
    Mute,
}
