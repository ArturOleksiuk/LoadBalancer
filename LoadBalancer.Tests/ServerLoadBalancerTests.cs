using LoadBalancer.Core;
using LoadBalancer.Core.Strategies;

namespace LoadBalancer.Tests;

public sealed class ServerLoadBalancerTests
{
    private static readonly string[] CaseDistinctIds = ["A", "a"];

    [Fact]
    [Trait("Priority", "High")]
    public void OpenConnection_UsesStrategyAndCountsOnlyTheSelectedServer()
    {
        var first = new Server("A");
        var second = new Server("B");
        using Connection existing = first.OpenConnection();
        var balancer = new ServerLoadBalancer([first, second], new LeastConnectionsStrategy());

        using Connection opened = balancer.OpenConnection();

        Assert.Same(second, opened.Server);
        Assert.Equal(1, first.ActiveConnections);
        Assert.Equal(1, second.ActiveConnections);
    }

    [Fact]
    [Trait("Priority", "High")]
    public void TryOpenConnection_WithOneServer_ReturnsAnActiveConnection()
    {
        var server = new Server("A");
        var balancer = new ServerLoadBalancer([server], new RoundRobinStrategy());

        bool opened = balancer.TryOpenConnection(out Connection? connection);
        using var cleanup = connection;

        Assert.True(opened);
        Assert.NotNull(connection);
        Assert.Same(server, connection.Server);
        Assert.Equal(1, server.ActiveConnections);
    }

    [Fact]
    [Trait("Priority", "Medium")]
    public void Constructor_CopiesPoolMembershipButRetainsServerInstances()
    {
        var original = new Server("A");
        Server[] source = [original];

        var balancer = new ServerLoadBalancer(source, new RoundRobinStrategy());
        source[0] = new Server("B");
        using Connection opened = balancer.OpenConnection();

        Assert.Same(original, Assert.Single(balancer.Servers));
        Assert.Same(original, opened.Server);
    }

    [Fact]
    [Trait("Priority", "Low")]
    public void Constructor_RejectsNullPool()
    {
        var strategy = new RoundRobinStrategy();

        Assert.Throws<ArgumentNullException>("servers", () => new ServerLoadBalancer(null!, strategy));
    }

    [Fact]
    [Trait("Priority", "Low")]
    public void Constructor_RejectsNullStrategy()
    {
        Server[] servers = [new("A")];

        Assert.Throws<ArgumentNullException>("strategy", () => new ServerLoadBalancer(servers, null!));
    }

    [Fact]
    [Trait("Priority", "Medium")]
    public void Constructor_RejectsEmptyPool()
    {
        var strategy = new RoundRobinStrategy();

        Assert.Throws<ArgumentException>("servers", () => new ServerLoadBalancer([], strategy));
    }

    [Fact]
    [Trait("Priority", "Medium")]
    public void Constructor_RejectsNullPoolMember()
    {
        Server[] servers = [new("A"), null!];
        var strategy = new RoundRobinStrategy();

        Assert.Throws<ArgumentException>("servers", () => new ServerLoadBalancer(servers, strategy));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("  A  ")]
    [Trait("Priority", "Medium")]
    public void Constructor_RejectsDuplicateNormalizedIds(string secondId)
    {
        Server[] servers = [new("A"), new(secondId)];
        var strategy = new RoundRobinStrategy();

        Assert.Throws<ArgumentException>("servers", () => new ServerLoadBalancer(servers, strategy));
    }

    [Fact]
    [Trait("Priority", "Low")]
    public void Constructor_AcceptsIdsThatDifferOnlyInCase()
    {
        Server[] servers = [new("A"), new("a")];

        var balancer = new ServerLoadBalancer(servers, new RoundRobinStrategy());

        Assert.Equal(CaseDistinctIds, balancer.Servers.Select(server => server.Id).ToArray());
    }
}
