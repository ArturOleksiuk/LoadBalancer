using System.Diagnostics.CodeAnalysis;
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

    public Connection OpenConnection()
    {
        return TryOpenConnection(out Connection? connection)
            ? connection
            : throw new InvalidOperationException("No available servers can accept a connection.");
    }

    /// <summary>
    /// Opens a connection, or returns false if all servers are unavailable.
    /// </summary>
    public bool TryOpenConnection([NotNullWhen(true)] out Connection? connection)
    {
        Server? server = _strategy.SelectServer(Servers);
        if (server is null)
        {
            if (Servers.Any(candidate => candidate.IsAvailable))
            {
                throw new InvalidOperationException("The strategy did not select a server from the available servers.");
            }

            connection = null;
            return false;
        }

        EnsureServerBelongsToPool(server);
        connection = server.OpenConnection();
        return true;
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
