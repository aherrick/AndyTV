using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using AndyTV.Data.Services;
using Herrick.AI;

namespace AndyTV;

// Asks your AI whether a picture of the channel shows its program or a commercial, through Herrick.AI.
sealed class CommercialAi
{
    // Claude Code signed in to a Claude plan, then Codex signed in to a ChatGPT plan, each on its cheapest model.
    public const string DefaultConfig = """
        {
          "claude": { "model": "claude-haiku-5-5", "effort": "low", "cli": {} },
          "openai": { "model": "gpt-6-luna", "effort": "low", "cli": {} }
        }
        """;

    private static readonly JsonDocumentOptions ConfigOptions =
        new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private readonly HerrickAI _ai;
    private readonly string _prompt;

    // Null is the default for each. Throws JsonException or ArgumentException, with the reason, for a config that won't work.
    public CommercialAi(string config, string prompt)
    {
        config ??= DefaultConfig;
        // Read as written first, so an error names the line it's on.
        Settings.Parse(config);
        _ai = new HerrickAI(Settings.Parse(WithTimeout(config)));
        _prompt = prompt ?? CommercialPrompt.Default;
    }

    // Herrick.AI gives a connection 5 minutes to answer, long after a picture of live TV is any use.
    private static string WithTimeout(string config)
    {
        var settings = JsonNode.Parse(config, new JsonNodeOptions { PropertyNameCaseInsensitive = true }, ConfigOptions).AsObject();
        settings.TryAdd("timeoutSeconds", 30);
        return settings.ToJsonString();
    }

    // Throws UnavailableException, with the reasons, when nothing in the config answers.
    public async Task<(CommercialAnswer Answer, Result Result, TimeSpan Took)> AskAsync(byte[] picture, string channel)
    {
        var file = Path.Combine(Path.GetTempPath(), $"AndyTV-{Guid.NewGuid():N}.jpg");
        // Closing AndyTV during a check ends it before its own cleanup.
        AppDomain.CurrentDomain.ProcessExit += DeletePicture;
        try
        {
            await File.WriteAllBytesAsync(file, picture);
            var prompt = new Prompt($"{_prompt}\n\nChannel: {channel}", Part.Image(file))
            {
                Instructions = CommercialPrompt.AnswerFormat,
            };
            var started = Stopwatch.GetTimestamp();
            // Starting a CLI blocks for a moment, so it's kept off the UI thread.
            var result = await Task.Run(() => _ai.QueryAsync(prompt));
            return (CommercialPrompt.Read(result.Text), result, Stopwatch.GetElapsedTime(started));
        }
        finally
        {
            AppDomain.CurrentDomain.ProcessExit -= DeletePicture;
            File.Delete(file);
        }

        void DeletePicture(object sender, EventArgs e) => File.Delete(file);
    }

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
