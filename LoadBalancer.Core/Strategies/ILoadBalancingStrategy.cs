namespace LoadBalancer.Core.Strategies;

/// <summary>
/// Selects a server without opening a connection or modifying server state.
/// </summary>
public interface ILoadBalancingStrategy
{
    /// <summary>
    /// Returns an available server, or null if none is available.
    /// </summary>
    Server? SelectServer(IReadOnlyList<Server> servers);
}
