using LoadBalancer.Core;
using LoadBalancer.Core.Strategies;

namespace LoadBalancer.Tests;

public sealed class RoundRobinStrategyTests
{
    [Theory]
    [InlineData(true, true, true, "ABCABC")]
    [InlineData(false, true, true, "BCBCBC")]
    [InlineData(true, false, true, "ACACAC")]
    [InlineData(false, true, false, "BBBBBB")]
    [Trait("Priority", "High")]
    public void SelectServer_CyclesThroughAvailableServers(bool a, bool b, bool c, string expectedOrder)
    {
        Server[] servers = [new("A", a), new("B", b), new("C", c)];
        var strategy = new RoundRobinStrategy();

        string?[] selectedIds = Enumerable.Range(0, expectedOrder.Length)
            .Select(_ => strategy.SelectServer(servers)?.Id)
            .ToArray();

        Assert.Equal(expectedOrder.Select(id => id.ToString()).ToArray(), selectedIds);
        Assert.All(servers, server => Assert.Equal(0, server.ActiveConnections));
    }

    [Fact]
    [Trait("Priority", "High")]
    public void SelectServer_ResumesFromPreviousPositionAfterPoolRecovers()
    {
        Server[] servers = [new("A"), new("B")];
        var strategy = new RoundRobinStrategy();
        Server? first = strategy.SelectServer(servers);
        servers[0].SetAvailability(false);
        servers[1].SetAvailability(false);

        Server? duringOutage = strategy.SelectServer(servers);
        servers[0].SetAvailability(true);
        servers[1].SetAvailability(true);
        Server? afterRecovery = strategy.SelectServer(servers);

        Assert.Same(servers[0], first);
        Assert.Null(duringOutage);
        Assert.Same(servers[1], afterRecovery);
    }

    [Fact]
    [Trait("Priority", "Medium")]
    public void SelectServer_WithSingleServer_ReturnsItOnEveryCall()
    {
        Server[] servers = [new("A")];
        var strategy = new RoundRobinStrategy();

        Server? first = strategy.SelectServer(servers);
        Server? second = strategy.SelectServer(servers);

        Assert.Same(servers[0], first);
        Assert.Same(servers[0], second);
    }

    [Fact]
    [Trait("Priority", "Low")]
    public void SelectServer_WithEmptyList_ReturnsNull()
    {
        var strategy = new RoundRobinStrategy();

        Server? selected = strategy.SelectServer(Array.Empty<Server>());

        Assert.Null(selected);
    }

    [Fact]
    [Trait("Priority", "Low")]
    public void SelectServer_RejectsNullList()
    {
        var strategy = new RoundRobinStrategy();

        Assert.Throws<ArgumentNullException>("servers", () => strategy.SelectServer(null!));
    }

    [Fact]
    [Trait("Priority", "Medium")]
    public void SelectServer_RejectsNullElementEvenAfterAvailableServer()
    {
        Server[] servers = [new("A"), null!];
        var strategy = new RoundRobinStrategy();

        Assert.Throws<ArgumentException>("servers", () => strategy.SelectServer(servers));
    }
}
