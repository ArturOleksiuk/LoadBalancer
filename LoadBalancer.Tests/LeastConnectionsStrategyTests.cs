using LoadBalancer.Core;
using LoadBalancer.Core.Strategies;

namespace LoadBalancer.Tests;

public sealed class LeastConnectionsStrategyTests
{
    private static readonly int[] ExpectedConnectionCounts = [0, 2, 1];

    [Fact]
    [Trait("Priority", "High")]
    public void SelectServer_SkipsUnavailableServerAndChoosesAvailableMinimum()
    {
        Server[] servers = [new("offline", false), new("busy"), new("lighter")];
        using Connection busyFirst = servers[1].OpenConnection();
        using Connection busySecond = servers[1].OpenConnection();
        using Connection lighter = servers[2].OpenConnection();
        var strategy = new LeastConnectionsStrategy();

        Server? selected = strategy.SelectServer(servers);

        Assert.Same(servers[2], selected);
        Assert.Equal(ExpectedConnectionCounts, servers.Select(server => server.ActiveConnections).ToArray());
    }

    [Fact]
    [Trait("Priority", "Medium")]
    public void SelectServer_WithEqualLoad_ChoosesFirstInSuppliedOrder()
    {
        Server[] servers = [new("Z"), new("A")];
        var strategy = new LeastConnectionsStrategy();

        Server? selected = strategy.SelectServer(servers);

        Assert.Same(servers[0], selected);
    }

    [Fact]
    [Trait("Priority", "High")]
    public void SelectServer_UsesCurrentLoadAfterConnectionCloses()
    {
        Server[] servers = [new("A"), new("B")];
        using Connection firstConnection = servers[0].OpenConnection();
        using Connection secondConnection = servers[0].OpenConnection();
        using Connection otherConnection = servers[1].OpenConnection();
        var strategy = new LeastConnectionsStrategy();

        Server? beforeClose = strategy.SelectServer(servers);
        firstConnection.Dispose();
        secondConnection.Dispose();
        Server? afterClose = strategy.SelectServer(servers);

        Assert.Same(servers[1], beforeClose);
        Assert.Same(servers[0], afterClose);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [Trait("Priority", "Medium")]
    public void SelectServer_WithNoAvailableCandidates_ReturnsNull(int serverCount)
    {
        Server[] servers = Enumerable.Range(0, serverCount)
            .Select(index => new Server($"Server-{index}", isAvailable: false))
            .ToArray();
        var strategy = new LeastConnectionsStrategy();

        Server? selected = strategy.SelectServer(servers);

        Assert.Null(selected);
    }

    [Fact]
    [Trait("Priority", "Low")]
    public void SelectServer_RejectsNullList()
    {
        var strategy = new LeastConnectionsStrategy();

        Assert.Throws<ArgumentNullException>("servers", () => strategy.SelectServer(null!));
    }

    [Fact]
    [Trait("Priority", "Medium")]
    public void SelectServer_RejectsNullElement()
    {
        Server[] servers = [new("A"), null!];
        var strategy = new LeastConnectionsStrategy();

        Assert.Throws<ArgumentException>("servers", () => strategy.SelectServer(servers));
    }
}
