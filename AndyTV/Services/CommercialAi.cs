using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using AndyTV.Data.Models;
using Herrick.AI;

namespace AndyTV;

// Asks your AI whether a picture of the channel shows its program or a commercial, through Herrick.AI.
sealed class CommercialAi
{
    // The ones to pick in the menu, the default first: a small and a bigger model on a Claude plan, signed in to Claude
    // Code, and the same on a ChatGPT plan, signed in to Codex. Each has the effort that did best on recorded channels. More
    // isn't always better: Sonnet misses more commercials with it.
    public static readonly (string Name, string Provider, string Model, string Effort)[] Models =
    [
        ("Claude Haiku", "claude", "claude-haiku-5-5", "high"),
        ("Claude Sonnet", "claude", "claude-sonnet-5-6", "low"),
        ("ChatGPT Luna", "openai", "gpt-6-luna", "low"),
        ("ChatGPT Terra", "openai", "gpt-6.1-terra", "low"),
    ];

    private static readonly JsonDocumentOptions ConfigOptions =
        new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private readonly Settings _settings;
    private readonly string _prompt;
    private HerrickAI _ai;
    private bool _introduced;

    static CommercialAi()
    {
        // Claude Code otherwise takes about twice as long to answer, as it looks for updates and sends telemetry each time.
        Environment.SetEnvironmentVariable("CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC", "1");
        // And it costs twice as much, as it keeps each picture for a next question that never comes.
        Environment.SetEnvironmentVariable("DISABLE_PROMPT_CACHING", "1");
    }

    // Null is the default for each. Throws JsonException or ArgumentException, with the reason, for a config that won't work.
    public CommercialAi(string config, string prompt)
    {
        config ??= ConfigFor(null);
        // Read as written first, so an error names the line it's on.
        Settings.Parse(config);
        _settings = Settings.Parse(WithShortWaits(config));
        _ai = new HerrickAI(_settings);
        _prompt = prompt ?? CommercialPrompt.Default;
    }

    public static bool UsesOwnConfig(LocalConfig settings) => settings.AiModel is null && settings.AiConfig is not null;

    public static string ConfigInUse(LocalConfig settings) =>
        UsesOwnConfig(settings) ? settings.AiConfig : ConfigFor(settings.AiModel);

    // The config for one in the menu, or the default. When its plan can't answer, such as when it's used up, the other plan's
    // model of the same size does.
    public static string ConfigFor(string name)
    {
        var pick = Math.Max(0, Array.FindIndex(Models, model => model.Name == name));
        return $$"""
            {
              {{Line(pick)}},
              {{Line((pick + 2) % Models.Length)}}
            }
            """;

        static string Line(int index) =>
            $$"""
            "{{Models[index].Provider}}": { "model": "{{Models[index].Model}}", "effort": "{{Models[index].Effort}}", "cli": {} }
            """;
    }

    // Herrick.AI gives an AI 5 minutes to answer, and passes over one that failed for another 5. A picture of live TV is no
    // use by then, and one slow answer shouldn't leave the rest of a break to the second choice.
    private static string WithShortWaits(string config)
    {
        var settings = JsonNode.Parse(config, new JsonNodeOptions { PropertyNameCaseInsensitive = true }, ConfigOptions).AsObject();
        settings.TryAdd("timeoutSeconds", 10);
        settings.TryAdd("cooldownSeconds", 30);
        return settings.ToJsonString();
    }

    // Whether the channel's own logo is on the screen is null when it isn't asked. Throws UnavailableException, with the
    // reasons, when nothing in the config answers.
    public async Task<(CommercialAnswer Answer, bool? Logo, Result Result, TimeSpan Took)> AskAsync(
        byte[] picture,
        string channel,
        CommercialAnswer last = CommercialAnswer.Unsure,
        bool muted = false)
    {
        var file = Path.Combine(Path.GetTempPath(), $"AndyTV-{Guid.NewGuid():N}.jpg");
        // Closing AndyTV during a check ends it before its own cleanup.
        AppDomain.CurrentDomain.ProcessExit += DeletePicture;
        try
        {
            await File.WriteAllBytesAsync(file, picture);
            var asksForLogo = CommercialPrompt.AsksForLogo(last, muted);
            var prompt = new Prompt($"{_prompt}\n\n{CommercialPrompt.About(channel, last, muted)}", Part.Image(file))
            {
                Instructions = CommercialPrompt.AnswerFormat(asksForLogo),
            };
            var started = Stopwatch.GetTimestamp();
            // Starting a CLI blocks for a moment, so it's kept off the UI thread.
            var result = await Task.Run(() =>
            {
                RefreshPath();
                return _ai.QueryAsync(prompt);
            });
            var took = Stopwatch.GetElapsedTime(started);
            bool? logo = asksForLogo ? CommercialPrompt.ReadLogo(result.Text) : null;
            return (CommercialPrompt.Read(result.Text), logo, result, took);
        }
        catch (UnavailableException)
        {
            // Passing over whatever failed is right while another AI can take over. Here none could, so the next picture
            // starts fresh.
            _ai = new HerrickAI(_settings);
            throw;
        }
        finally
        {
            AppDomain.CurrentDomain.ProcessExit -= DeletePicture;
            File.Delete(file);
        }

        void DeletePicture(object sender, EventArgs e) => File.Delete(file);
    }

    // Windows gives a program the PATH as it was when the program started. Without this, a CLI installed while AndyTV is
    // open isn't found until AndyTV restarts.
    private static void RefreshPath()
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        var added = Folders(Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine))
            .Concat(Folders(Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User)))
            .Except(Folders(path), StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (added.Count > 0)
        {
            Environment.SetEnvironmentVariable("PATH", string.Join(Path.PathSeparator, [path, .. added]));
        }

        static string[] Folders(string path) =>
            path?.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
    }

    // Who answers, the first time one does, and null after that. The menu can't tell whether a plan is signed in.
    public string Introduce(Result result)
    {
        if (_introduced)
        {
            return null;
        }
        _introduced = true;
        var first = NameOf(result.Attempts[0].Model);
        var who = NameOf(result.Route.Model);
        // An own config can try the same model twice, such as on a plan and then with an API key.
        return result.Attempts.Count > 1 && first != who
            ? $"{first} can't answer, so {who} is watching for commercials"
            : $"{who} is watching for commercials";
    }

    // The menu's name for one of its picks. Any other goes by its model, its effort and how it was reached.
    public static string NameOf(CommercialUse use) =>
        Models.Where(pick => $"{pick.Provider}-cli" == use.Via && pick.Model == use.Model && pick.Effort == use.Effort)
            .Select(pick => pick.Name)
            .FirstOrDefault()
        ?? $"{use.Model}{(use.Effort is null ? "" : $", {use.Effort}")} ({use.Via})";

    private static string NameOf(string model) =>
        Models.Where(choice => choice.Model == model).Select(choice => choice.Name).FirstOrDefault() ?? model;

    // Who answered and what's left of the plan: "claude-cli (claude-haiku-5-5), 64% of 5-hour and 93% of 7-day left".
    public static string Describe(Result result)
    {
        var left = (result.Limits ?? [])
            .Where(limit => limit.Unit == LimitUnit.Percent)
            .Select(limit => $"{limit.Remaining:0}% of {limit.Name}")
            .ToList();
        var who = $"{result.Route.Id} ({result.Model})";
        return left.Count > 0 ? $"{who}, {string.Join(" and ", left)} left" : who;
    }
}
