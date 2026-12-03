namespace LoadBalancer.Core;

/// <summary>
/// Represents a server and manages its connections in a single-threaded simulation.
/// </summary>
public sealed class Server
{
    public Server(string id, bool isAvailable = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        Id = id.Trim();
        IsAvailable = isAvailable;
    }

    public string Id { get; }

    public bool IsAvailable { get; private set; }

    public int ActiveConnections { get; private set; }

    public void SetAvailability(bool isAvailable)
    {
        IsAvailable = isAvailable;
    }

    public void OpenConnection()
    {
        if (!IsAvailable)
        {
            throw new InvalidOperationException($"Server '{Id}' is unavailable.");
        }

        if (ActiveConnections == int.MaxValue)
        {
            throw new InvalidOperationException($"Server '{Id}' has reached the connection limit.");
        }

        ActiveConnections++;
    }

    public void CloseConnection()
    {
        if (ActiveConnections == 0)
        {
            throw new InvalidOperationException($"Server '{Id}' has no active connections to close.");
        }

        // Existing connections can close even after the server becomes unavailable.
        ActiveConnections--;
    }
}
