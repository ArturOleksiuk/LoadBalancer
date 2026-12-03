namespace LoadBalancer.Core;

/// <summary>
/// Represents one active connection until it is disposed.
/// </summary>
public sealed class Connection : IDisposable
{
    private bool _isClosed;

    internal Connection(Server server) => Server = server;

    public Server Server { get; }

    public void Dispose()
    {
        if (_isClosed)
        {
            return;
        }

        Server.CloseConnection();
        _isClosed = true;
    }
}
