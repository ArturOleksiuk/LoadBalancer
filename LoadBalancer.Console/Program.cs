using System.Text;
using LoadBalancer.Core;
using LoadBalancer.Core.Strategies;

Console.OutputEncoding = Encoding.UTF8;

Console.WriteLine("Моделювання балансування навантаження");
Console.WriteLine("Кожен запит відкриває з'єднання, яке залишається активним до явного закриття.");

RunSimulation("Round Robin", new RoundRobinStrategy());
RunSimulation("Least Connections", new LeastConnectionsStrategy());
DemonstrateIndependentPools();
DemonstrateValidation();

static void RunSimulation(string algorithmName, ILoadBalancingStrategy strategy)
{
    Console.WriteLine($"\n=== {algorithmName} ===");

    Server[] servers = [new("Server-A"), new("Server-B"), new("Server-C")];
    var balancer = new ServerLoadBalancer(servers, strategy);

    using Connection firstExisting = servers[0].OpenConnection();
    using Connection secondExisting = servers[0].OpenConnection();
    using Connection existingOnB = servers[1].OpenConnection();
    var requests = new List<Connection>();

    try
    {
        PrintServers("Початкове навантаження", balancer.Servers);
        Console.WriteLine("\nРозподіл шести нових запитів:");
        OpenRequests(6);

        Console.WriteLine("\nЗакриття з'єднань запитів 6 і 5:");
        for (int request = 6; request >= 5; request--)
        {
            Connection connection = requests[request - 1];
            connection.Dispose();
            Console.WriteLine($"  Запит {request}: {connection.Server.Id}; залишилося з'єднань: {connection.Server.ActiveConnections}");
        }

        Connection closedConnection = requests[5];
        int before = closedConnection.Server.ActiveConnections;
        closedConnection.Dispose();
        Console.WriteLine($"  Повторне закриття запиту 6: {before} → {closedConnection.Server.ActiveConnections}.");

        servers[1].SetAvailability(false);
        Console.WriteLine("\nServer-B недоступний. Розподіл ще трьох запитів:");
        OpenRequests(3);

        existingOnB.Dispose();
        Console.WriteLine("  На недоступному Server-B закрито одне раніше відкрите з'єднання.");
        PrintServers("Стан після зміни доступності", balancer.Servers);

        foreach (Server server in balancer.Servers)
        {
            server.SetAvailability(false);
        }

        if (balancer.TryOpenConnection(out Connection? unexpectedConnection))
        {
            unexpectedConnection.Dispose();
            throw new InvalidOperationException("A connection opened while all servers were unavailable.");
        }

        Console.WriteLine("\nУсі сервери недоступні. Нове з'єднання відхилено.");

        servers[1].SetAvailability(true);
        using Connection recovered = balancer.OpenConnection();
        Console.WriteLine($"\nServer-B знову доступний. Новий запит → {recovered.Server.Id}.");
    }
    finally
    {
        foreach (Connection connection in requests)
        {
            connection.Dispose();
        }
    }

    firstExisting.Dispose();
    secondExisting.Dispose();
    PrintServers("Завершення симуляції: усі з'єднання закрито", balancer.Servers);

    void OpenRequests(int count)
    {
        for (int index = 0; index < count; index++)
        {
            Connection connection = balancer.OpenConnection();
            requests.Add(connection);
            Server server = connection.Server;
            Console.WriteLine($"  Запит {requests.Count} → {server.Id}, активних з'єднань: {server.ActiveConnections}");
        }
    }
}

static void DemonstrateIndependentPools()
{
    Console.WriteLine("\n=== Два пули зі спільною стратегією Round Robin ===");
    var strategy = new RoundRobinStrategy();
    var firstPool = new ServerLoadBalancer([new("A1"), new("A2")], strategy);
    var secondPool = new ServerLoadBalancer([new("B1"), new("B2")], strategy);

    for (int request = 1; request <= 2; request++)
    {
        using Connection first = firstPool.OpenConnection();
        using Connection second = secondPool.OpenConnection();
        Console.WriteLine($"  Запит {request} у кожному пулі → {first.Server.Id}, {second.Server.Id}.");
    }
}

static void PrintServers(string title, IReadOnlyList<Server> servers)
{
    Console.WriteLine($"\n{title}:");

    foreach (Server server in servers)
    {
        string availability = server.IsAvailable ? "доступний" : "недоступний";
        Console.WriteLine($"  {server.Id}: {availability}, активних з'єднань: {server.ActiveConnections}");
    }
}

static void DemonstrateValidation()
{
    Console.WriteLine("\n=== Валідація вхідних даних ===");

    ShowRejectedOperation("Порожній ідентифікатор", () => _ = new Server(" "));
    ShowRejectedOperation("Керівний символ в ідентифікаторі", () => _ = new Server("Server\tA"));
    ShowRejectedOperation("Порожній список серверів",
        () => _ = new ServerLoadBalancer(Array.Empty<Server>(), new RoundRobinStrategy()));
    ShowRejectedOperation("Повторення ідентифікаторів",
        () => _ = new ServerLoadBalancer([new Server("A"), new Server("A")], new LeastConnectionsStrategy()));
}

static void ShowRejectedOperation(string description, Action operation)
{
    try
    {
        operation();
    }
    catch (ArgumentException exception)
    {
        Console.WriteLine($"  {description}: {exception.Message}");
    }
}
