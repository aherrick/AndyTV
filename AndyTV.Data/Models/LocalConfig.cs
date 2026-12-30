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

    // A Herrick.AI config (its ai.json) and what the AI is asked about commercials; null = the default for each.
    public string AiConfig { get; set; }
    public string CommercialPrompt { get; set; }
}

public enum SleepAction
{
    CloseApp,
    StopPlayback,
    Mute,
}
