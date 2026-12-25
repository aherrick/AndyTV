using AndyTV.Data.Models;
using AndyTV.Data.Services;

namespace AndyTV.Tests;

[TestClass]
public sealed class RecentChannelServiceTests
{
    private readonly RecentChannelService _service = new(new MemoryStorage());

    // Recents a, b, c, d, e with a playing.
    [TestInitialize]
    public void PlayFive()
    {
        foreach (var url in (string[])["e", "d", "c", "b", "a"])
        {
            Watch(url);
        }
    }

    [TestMethod]
    [DataRow(1, "b c d e a")]
    [DataRow(-1, "e d c b a")]
    public void SteppingReachesEveryRecentWhileEachOnePlays(int direction, string expected)
    {
        var current = "a";
        List<string> visited = [];
        for (var i = 0; i < 5; i++)
        {
            current = Step(current, direction);
            Watch(current);
            visited.Add(current);
        }
        Assert.AreEqual(expected, string.Join(' ', visited));
    }

    [TestMethod]
    public void SteppingBackReturnsToTheChannelBefore()
    {
        Watch(Step("a", 1));
        Watch(Step("b", 1));
        Assert.AreEqual("b", Step("c", -1));
    }

    [TestMethod]
    public void AChannelThatNeverPlaysIsSteppedPast()
    {
        Assert.AreEqual("b", Step("a", 1));
        Assert.AreEqual("c", Step("b", 1));
    }

    [TestMethod]
    public void AnotherPickStartsOverFromTheLatestOrder()
    {
        Watch(Step("a", 1));
        Watch("d");
        Assert.AreEqual("b", Step("d", 1));
    }

    [TestMethod]
    public void ANewChannelIsReachableAfterReturningToWhereSteppingStopped()
    {
        Watch(Step("a", 1));
        Watch("x");
        Watch("b");
        Assert.AreEqual("x", Step("b", 1));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("never-played")]
    public void OffTheListSteppingStartsAtTheLatestOrTheOldest(string current)
    {
        Assert.AreEqual("a", Step(current, 1));
        Assert.AreEqual("e", Step(current, -1));
    }

    private string Step(string current, int direction) => _service.GetRelative(current, direction).Url;

    private void Watch(string url) => _service.AddOrPromote(new Channel { Url = url });

    private sealed class MemoryStorage : IStorageProvider
    {
        private readonly Dictionary<string, string> _files = [];

        public string ReadText(string fileName) => _files[fileName];

        public void WriteText(string fileName, string content) => _files[fileName] = content;

        public bool FileExists(string fileName) => _files.ContainsKey(fileName);
    }
}
