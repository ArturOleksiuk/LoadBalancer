using System.Runtime.CompilerServices;

namespace LoadBalancer.Core.Strategies;

public sealed class RoundRobinStrategy : ILoadBalancingStrategy
{
    // ServerLoadBalancer passes the same list instance for every request to its pool.
    private readonly ConditionalWeakTable<IReadOnlyList<Server>, PoolCursor> _poolCursors = new();

    public Server? SelectServer(IReadOnlyList<Server> servers)
    {
        ArgumentNullException.ThrowIfNull(servers);

        if (servers.Any(server => server is null))
        {
            throw new ArgumentException("The server list cannot contain null entries.", nameof(servers));
        }

        PoolCursor cursor = _poolCursors.GetValue(servers, static _ => new PoolCursor());

        for (int attempt = 0; attempt < servers.Count; attempt++)
        {
            // A caller outside ServerLoadBalancer may shrink the list between calls.
            cursor.NextServerIndex %= servers.Count;
            Server server = servers[cursor.NextServerIndex];
            cursor.NextServerIndex = (cursor.NextServerIndex + 1) % servers.Count;

            if (server.IsAvailable)
            {
                return server;
            }
        }

        return null;
    }

    private sealed class PoolCursor
    {
        public int NextServerIndex { get; set; }
    }
}
