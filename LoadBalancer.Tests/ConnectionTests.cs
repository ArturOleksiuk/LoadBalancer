using LoadBalancer.Core;

namespace LoadBalancer.Tests;

public sealed class ConnectionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Priority", "High")]
    public void Dispose_ClosesConnectionRegardlessOfServerAvailability(bool isAvailable)
    {
        var server = new Server("A");
        using Connection connection = server.OpenConnection();
        server.SetAvailability(isAvailable);

        connection.Dispose();

        Assert.Equal(0, server.ActiveConnections);
        Assert.Equal(isAvailable, server.IsAvailable);
    }

    [Fact]
    [Trait("Priority", "High")]
    public void UsingScope_ClosesOnlyItsOwnConnection()
    {
        var server = new Server("A");
        using Connection existing = server.OpenConnection();
        Connection temporary = server.OpenConnection();
        int countInScope;

        using (temporary)
        {
            countInScope = server.ActiveConnections;
        }

        Assert.NotSame(existing, temporary);
        Assert.Equal(2, countInScope);
        Assert.Equal(1, server.ActiveConnections);
    }
}
