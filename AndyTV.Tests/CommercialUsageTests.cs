using System.Text.Json;

namespace AndyTV.Tests;

[TestClass]
public sealed class CommercialUsageTests
{
    private static readonly DateTime Now = new(2026, 12, 30, 22, 0, 0, DateTimeKind.Utc);

    private static readonly CommercialUse Haiku = new(Now, "claude-cli", "claude-haiku-5-5", "high", 100, 5, 0.0137m, 0);
    private static readonly CommercialUse Sonnet = Haiku with { Model = "claude-sonnet-5-6", Effort = "low", Minutes = 12, ApiPrice = 0.5m };

    [TestMethod]
    public void EachAiAndEffortIsAddedUpWithTheLongestFirst()
    {
        var uses = CommercialUsage.Sum([Haiku, Sonnet, Haiku with { At = Now.AddMinutes(5) }, Haiku with { Effort = "low" }]);

        Assert.AreSequenceEqual(
            new[]
            {
                Sonnet,
                Haiku with { At = Now.AddMinutes(5), Checks = 200, Minutes = 10, ApiPrice = 0.0274m },
                Haiku with { Effort = "low" },
            },
            uses);
    }

    [TestMethod]
    public void APlanAndAKeyAreApart()
    {
        var key = Haiku with { Via = "claude-api", ApiPrice = 0, Charged = 0.0137m };
        Assert.HasCount(2, CommercialUsage.Sum([Haiku, key]));
    }

    [TestMethod]
    public void OlderAndDamagedLinesAreLeftOut()
    {
        string[] lines =
        [
            JsonSerializer.Serialize(Sonnet with { At = Now.AddDays(-8) }),
            JsonSerializer.Serialize(Haiku with { At = Now.AddDays(-6) }),
            JsonSerializer.Serialize(Haiku)[..40],
            "",
            JsonSerializer.Serialize(Haiku),
        ];

        Assert.AreSequenceEqual(
            new[] { Haiku with { Checks = 200, Minutes = 10, ApiPrice = 0.0274m } },
            CommercialUsage.Read(lines, Now.AddDays(-7)));
    }

    [TestMethod]
    [DataRow(0.4, "under 1 min")]
    [DataRow(59.9, "59 min")]
    [DataRow(372.5, "6 h 12 min")]
    public void Time(double minutes, string text) => Assert.AreEqual(text, (Haiku with { Minutes = minutes }).Time);

    [TestMethod]
    [DataRow("claude-cli", 1.02, 0, "$1.02", "0.04%")]
    [DataRow("claude-cli", 1234.5, 0, "$1,234.50", "53.67%")]
    [DataRow("claude-cli", 0.004, 0, "under $0.01", "under 0.01%")]
    [DataRow("claude-cli", 0, 0, "\u2013", "\u2013", DisplayName = "Not reported")]
    [DataRow("copilot-cli", 1.02, 0, "$1.02", "\u2013", DisplayName = "Another plan")]
    [DataRow("claude-api", 0, 1.02, "$1.02", "paid", DisplayName = "An API key")]
    public void PriceAndShare(string via, double apiPrice, double charged, string price, string share)
    {
        var use = Haiku with { Via = via, ApiPrice = (decimal)apiPrice, Charged = (decimal)charged };
        Assert.AreEqual(price, use.Price);
        Assert.AreEqual(share, use.Share);
    }
}
