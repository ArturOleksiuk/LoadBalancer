namespace LoadBalancer.Core.Strategies;

public sealed class RoundRobinStrategy : ILoadBalancingStrategy
{
    private int _nextServerIndex;

    public Server? SelectServer(IReadOnlyList<Server> servers)
    {
        ArgumentNullException.ThrowIfNull(servers);

        if (servers.Any(server => server is null))
        {
            throw new ArgumentException("The server list cannot contain null entries.", nameof(servers));
        }

        for (int attempt = 0; attempt < servers.Count; attempt++)
        {
            // Normalize the cursor if this strategy receives a shorter list.
            _nextServerIndex %= servers.Count;
            Server server = servers[_nextServerIndex];
            _nextServerIndex = (_nextServerIndex + 1) % servers.Count;

            if (server.IsAvailable)
            {
                return server;
            }
        }

        return null;
    }
}
