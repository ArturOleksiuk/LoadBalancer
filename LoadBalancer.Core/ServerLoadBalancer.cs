using LoadBalancer.Core.Strategies;

namespace LoadBalancer.Core;

/// <summary>
/// Coordinates server selection and connection management for a fixed server pool.
/// </summary>
public sealed class ServerLoadBalancer
{
    private readonly ILoadBalancingStrategy _strategy;

    public ServerLoadBalancer(IEnumerable<Server> servers, ILoadBalancingStrategy strategy)
    {
        ArgumentNullException.ThrowIfNull(servers);
        ArgumentNullException.ThrowIfNull(strategy);

        Server[] serverArray = servers.ToArray();

        if (serverArray.Length == 0)
        {
            throw new ArgumentException("At least one server is required.", nameof(servers));
        }

        var identifiers = new HashSet<string>(StringComparer.Ordinal);

        foreach (Server server in serverArray)
        {
            if (server is null)
            {
                throw new ArgumentException("The server list cannot contain null entries.", nameof(servers));
            }

            if (!identifiers.Add(server.Id))
            {
                throw new ArgumentException($"Server identifier '{server.Id}' is duplicated.", nameof(servers));
            }
        }

        // A copy prevents callers from changing pool membership after validation.
        Servers = Array.AsReadOnly(serverArray);
        _strategy = strategy;
    }

    public IReadOnlyList<Server> Servers { get; }

    public Server OpenConnection()
    {
        Server server = _strategy.SelectServer(Servers)
            ?? throw new InvalidOperationException("No available servers can accept a connection.");

        EnsureServerBelongsToPool(server);
        server.OpenConnection();

        return server;
    }

    public void CloseConnection(Server server)
    {
        EnsureServerBelongsToPool(server);
        server.CloseConnection();
    }

    private void EnsureServerBelongsToPool(Server server)
    {
        ArgumentNullException.ThrowIfNull(server);

        if (!Servers.Contains(server))
        {
            throw new ArgumentException("The server does not belong to this load balancer.", nameof(server));
        }
    }
}
