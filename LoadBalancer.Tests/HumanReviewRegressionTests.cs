using LoadBalancer.Core;
using LoadBalancer.Core.Strategies;

namespace LoadBalancer.Tests;

public sealed class HumanReviewRegressionTests
{
    private static readonly string[] ExpectedFirstPoolOrder = ["A1", "A2", "A1"];
    private static readonly string[] ExpectedSecondPoolOrder = ["B1", "B2", "B1"];

    [Fact]
    [Trait("Priority", "High")]
    [Trait("Category", "Regression")]
    public void RepeatedDispose_DoesNotCloseAnotherConnectionOnTheSameServer()
    {
        var server = new Server("A");
        using Connection first = server.OpenConnection();
        using Connection second = server.OpenConnection();

        first.Dispose();
        first.Dispose();
        int remaining = server.ActiveConnections;
        second.Dispose();
        second.Dispose();

        Assert.Equal(1, remaining);
        Assert.Equal(0, server.ActiveConnections);
    }

    [Fact]
    [Trait("Priority", "High")]
    [Trait("Category", "Regression")]
    public void SharedRoundRobinStrategy_KeepsAnIndependentCycleForEachPool()
    {
        var strategy = new RoundRobinStrategy();
        var firstPool = new ServerLoadBalancer([new("A1"), new("A2")], strategy);
        var secondPool = new ServerLoadBalancer([new("B1"), new("B2")], strategy);

        using Connection firstA = firstPool.OpenConnection();
        using Connection firstB = secondPool.OpenConnection();
        using Connection secondA = firstPool.OpenConnection();
        using Connection secondB = secondPool.OpenConnection();
        using Connection thirdA = firstPool.OpenConnection();
        using Connection thirdB = secondPool.OpenConnection();

        Assert.Equal(ExpectedFirstPoolOrder, new[] { firstA.Server.Id, secondA.Server.Id, thirdA.Server.Id });
        Assert.Equal(ExpectedSecondPoolOrder, new[] { firstB.Server.Id, secondB.Server.Id, thirdB.Server.Id });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Priority", "High")]
    [Trait("Category", "Regression")]
    public void TryOpenConnection_DuringFullOutage_ReturnsFalseAndAllowsRecovery(bool useRoundRobin)
    {
        var first = new Server("A");
        var second = new Server("B", isAvailable: false);
        using Connection existing = first.OpenConnection();
        first.SetAvailability(false);
        var balancer = new ServerLoadBalancer([first, second], CreateStrategy(useRoundRobin));

        bool openedDuringOutage = balancer.TryOpenConnection(out Connection? duringOutage);
        using var outageCleanup = duringOutage;
        int countDuringOutage = first.ActiveConnections;
        second.SetAvailability(true);
        bool openedAfterRecovery = balancer.TryOpenConnection(out Connection? afterRecovery);
        using var recoveryCleanup = afterRecovery;

        Assert.False(openedDuringOutage);
        Assert.Null(duringOutage);
        Assert.Equal(1, countDuringOutage);
        Assert.True(openedAfterRecovery);
        Assert.NotNull(afterRecovery);
        Assert.Same(second, afterRecovery.Server);
        Assert.Equal(1, second.ActiveConnections);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Priority", "High")]
    [Trait("Category", "Regression")]
    public void OpenConnection_DuringFullOutage_ThrowsWithoutOpeningAConnection(bool useRoundRobin)
    {
        var server = new Server("A", isAvailable: false);
        var balancer = new ServerLoadBalancer([server], CreateStrategy(useRoundRobin));

        Assert.Throws<InvalidOperationException>(() => balancer.OpenConnection());
        Assert.Equal(0, server.ActiveConnections);
    }

    [Fact]
    [Trait("Priority", "High")]
    [Trait("Category", "Regression")]
    public void TryOpenConnection_WhenStrategyReturnsNullDespiteAvailability_Throws()
    {
        var server = new Server("A");
        var balancer = new ServerLoadBalancer([server], new StubStrategy(_ => null));

        Assert.Throws<InvalidOperationException>(() => balancer.TryOpenConnection(out _));
        Assert.Equal(0, server.ActiveConnections);
    }

    [Fact]
    [Trait("Priority", "High")]
    [Trait("Category", "Regression")]
    public void TryOpenConnection_RejectsForeignServerEvenWithMatchingId()
    {
        var member = new Server("A");
        var foreign = new Server("A");
        var balancer = new ServerLoadBalancer([member], new StubStrategy(_ => foreign));

        Assert.Throws<ArgumentException>("server", () => balancer.TryOpenConnection(out _));
        Assert.Equal(0, member.ActiveConnections);
        Assert.Equal(0, foreign.ActiveConnections);
    }

    [Fact]
    [Trait("Priority", "High")]
    [Trait("Category", "Regression")]
    public void TryOpenConnection_WhenStrategyReturnsUnavailableServer_PropagatesOpenFailure()
    {
        var unavailable = new Server("A", isAvailable: false);
        var available = new Server("B");
        var balancer = new ServerLoadBalancer([unavailable, available], new StubStrategy(_ => unavailable));

        Assert.Throws<InvalidOperationException>(() => balancer.TryOpenConnection(out _));
        Assert.Equal(0, unavailable.ActiveConnections);
        Assert.Equal(0, available.ActiveConnections);
    }

    [Fact]
    [Trait("Priority", "High")]
    [Trait("Category", "Regression")]
    public void TryOpenConnection_PropagatesStrategyExceptionEvenDuringOutage()
    {
        var server = new Server("A", isAvailable: false);
        var failure = new InvalidOperationException("Strategy failure");
        var balancer = new ServerLoadBalancer([server], new StubStrategy(_ => throw failure));

        var exception = Assert.Throws<InvalidOperationException>(() => balancer.TryOpenConnection(out _));

        Assert.Same(failure, exception);
        Assert.Equal(0, server.ActiveConnections);
    }

    [Theory]
    [InlineData("A\tB")]
    [InlineData("A\nB")]
    [InlineData("\rA")]
    [InlineData("A\0")]
    [InlineData("A\u007FB")]
    [InlineData("A\u2028B")]
    [InlineData("A\u2029")]
    [Trait("Priority", "High")]
    [Trait("Category", "Regression")]
    public void ServerConstructor_RejectsControlCharactersAndUnicodeSeparators(string id)
    {
        Assert.Throws<ArgumentException>(nameof(id), () => new Server(id));
    }

    private static ILoadBalancingStrategy CreateStrategy(bool useRoundRobin) =>
        useRoundRobin ? new RoundRobinStrategy() : new LeastConnectionsStrategy();

    private sealed class StubStrategy(Func<IReadOnlyList<Server>, Server?> selectServer) : ILoadBalancingStrategy
    {
        public Server? SelectServer(IReadOnlyList<Server> servers) => selectServer(servers);
    }
}
