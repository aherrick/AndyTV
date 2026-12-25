using AndyTV.Data.Services;

namespace AndyTV.Tests;

[TestClass]
public sealed class StreamHealthMonitorTests
{
    // Zero stall seconds, so whatever isn't given its startup time is stalled at once.
    private readonly StreamHealthMonitor _monitor = new(stallSeconds: 0, startupSeconds: 60);

    [TestMethod]
    public void AStreamStillOpeningGetsItsStartupTime() => Assert.IsFalse(_monitor.IsStalled(0, 0));

    [TestMethod]
    public void AStreamThatEndedBeforePlayingDoesNot() => Assert.IsTrue(_monitor.IsStalled(0, 0, ended: true));
}
