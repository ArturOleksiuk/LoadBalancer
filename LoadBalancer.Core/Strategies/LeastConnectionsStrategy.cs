namespace LoadBalancer.Core.Strategies;

public sealed class LeastConnectionsStrategy : ILoadBalancingStrategy
{
    public Server? SelectServer(IReadOnlyList<Server> servers)
    {
        ArgumentNullException.ThrowIfNull(servers);

        if (servers.Any(server => server is null))
        {
            throw new ArgumentException("The server list cannot contain null entries.", nameof(servers));
        }

        Server? selectedServer = null;

        foreach (Server server in servers)
        {
            // Keeping the first match makes equal-load selection deterministic.
            if (server.IsAvailable &&
                (selectedServer is null || server.ActiveConnections < selectedServer.ActiveConnections))
            {
                selectedServer = server;
            }
        }

        return selectedServer;
    }
}
