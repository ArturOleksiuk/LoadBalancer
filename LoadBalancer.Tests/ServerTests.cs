using LoadBalancer.Core;

namespace LoadBalancer.Tests;

public sealed class ServerTests
{
    [Theory]
    [InlineData("  Server A  ", true, "Server A")]
    [InlineData("A", false, "A")]
    [Trait("Priority", "Medium")]
    public void Constructor_NormalizesIdAndSetsInitialState(string id, bool isAvailable, string expectedId)
    {
        var server = new Server(id, isAvailable);

        Assert.Equal(expectedId, server.Id);
        Assert.Equal(isAvailable, server.IsAvailable);
        Assert.Equal(0, server.ActiveConnections);
    }

    [Fact]
    [Trait("Priority", "Low")]
    public void Constructor_RejectsNullId()
    {
        string? id = null;

        Assert.Throws<ArgumentNullException>(nameof(id), () => new Server(id!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Priority", "Low")]
    public void Constructor_RejectsBlankId(string id)
    {
        Assert.Throws<ArgumentException>(nameof(id), () => new Server(id));
    }

    [Fact]
    [Trait("Priority", "High")]
    public void OpenConnection_OnAvailableServer_ReturnsConnectionAndIncrementsCount()
    {
        var server = new Server("A");

        using Connection connection = server.OpenConnection();

        Assert.True(server.IsAvailable);
        Assert.Same(server, connection.Server);
        Assert.Equal(1, server.ActiveConnections);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    [Trait("Priority", "High")]
    public void OpenConnection_OnUnavailableServer_PreservesActiveCount(bool startAvailable, int expectedCount)
    {
        var server = new Server("A", startAvailable);
        using Connection? existing = startAvailable ? server.OpenConnection() : null;
        server.SetAvailability(false);

        Assert.Throws<InvalidOperationException>(() => server.OpenConnection());
        Assert.False(server.IsAvailable);
        Assert.Equal(expectedCount, server.ActiveConnections);
    }

    [Fact]
    [Trait("Priority", "Medium")]
    public void SetAvailability_RestoringServerAllowsAnotherConnection()
    {
        var server = new Server("A");
        using Connection existing = server.OpenConnection();
        server.SetAvailability(false);

        server.SetAvailability(true);
        using Connection next = server.OpenConnection();

        Assert.True(server.IsAvailable);
        Assert.Equal(2, server.ActiveConnections);
    }
}
