namespace LoadBalancer.Core;

/// <summary>
/// Represents a server and manages its connections in a single-threaded simulation.
/// </summary>
public sealed class Server
{
    public Server(string id, bool isAvailable = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        if (id.Any(character => char.IsControl(character) || character is '\u2028' or '\u2029'))
        {
            throw new ArgumentException("Server ID must be a single line without control characters.", nameof(id));
        }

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

    public Connection OpenConnection()
    {
        if (!IsAvailable)
        {
            throw new InvalidOperationException($"Server '{Id}' is unavailable.");
        }

        if (ActiveConnections == int.MaxValue)
        {
            throw new InvalidOperationException($"Server '{Id}' has reached the connection limit.");
        }

        var connection = new Connection(this);
        ActiveConnections++;
        return connection;
    }

    internal void CloseConnection()
    {
        if (ActiveConnections == 0)
        {
            throw new InvalidOperationException($"Server '{Id}' has no active connections to close.");
        }

        // Existing connections can close even after the server becomes unavailable.
        ActiveConnections--;
    }
}
