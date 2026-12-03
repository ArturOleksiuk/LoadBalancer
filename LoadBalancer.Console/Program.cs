using System.Text;
using LoadBalancer.Core;
using LoadBalancer.Core.Strategies;

Console.OutputEncoding = Encoding.UTF8;

Console.WriteLine("Моделювання балансування навантаження");
Console.WriteLine("Кожен запит відкриває з'єднання, яке залишається активним до явного закриття.");

RunSimulation("Round Robin", new RoundRobinStrategy());
RunSimulation("Least Connections", new LeastConnectionsStrategy());
DemonstrateValidation();

static void RunSimulation(string algorithmName, ILoadBalancingStrategy strategy)
{
    Console.WriteLine($"\n=== {algorithmName} ===");

    Server[] servers = [new("Server-A"), new("Server-B"), new("Server-C")];
    var balancer = new ServerLoadBalancer(servers, strategy);

    // Model existing traffic using the same connection lifecycle as new requests.
    servers[0].OpenConnection();
    servers[0].OpenConnection();
    servers[1].OpenConnection();
    PrintServers("Початкове навантаження", balancer.Servers);

    var connections = new List<Server>();
    Console.WriteLine("\nРозподіл шести нових запитів:");

    for (int request = 1; request <= 6; request++)
    {
        Server server = balancer.OpenConnection();
        connections.Add(server);
        Console.WriteLine($"  Запит {request} -> {server.Id}; активних з'єднань: {server.ActiveConnections}");
    }

    Console.WriteLine("\nЗакриття з'єднань запитів 6 і 5:");

    for (int index = connections.Count - 1; index >= connections.Count - 2; index--)
    {
        Server server = connections[index];
        balancer.CloseConnection(server);
        Console.WriteLine($"  Запит {index + 1}: {server.Id}; залишилося з'єднань: {server.ActiveConnections}");
    }

    servers[1].SetAvailability(false);
    Console.WriteLine("\nServer-B недоступний. Розподіл ще трьох запитів:");

    for (int request = 7; request <= 9; request++)
    {
        Server server = balancer.OpenConnection();
        Console.WriteLine($"  Запит {request} -> {server.Id}; активних з'єднань: {server.ActiveConnections}");
    }

    balancer.CloseConnection(servers[1]);
    Console.WriteLine("  На недоступному Server-B закрито одне раніше відкрите з'єднання.");
    PrintServers("Стан після зміни доступності", balancer.Servers);

    foreach (Server server in balancer.Servers)
    {
        server.SetAvailability(false);
    }

    Console.WriteLine("\nУсі сервери недоступні:");

    try
    {
        balancer.OpenConnection();
    }
    catch (InvalidOperationException exception)
    {
        Console.WriteLine($"  Нове з'єднання відхилено: {exception.Message}");
    }

    servers[1].SetAvailability(true);
    Server recoveredServer = balancer.OpenConnection();
    Console.WriteLine($"\nServer-B знову доступний. Новий запит -> {recoveredServer.Id}.");

    foreach (Server server in balancer.Servers)
    {
        while (server.ActiveConnections > 0)
        {
            balancer.CloseConnection(server);
        }
    }

    PrintServers("Завершення симуляції: усі з'єднання закрито", balancer.Servers);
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
    ShowRejectedOperation("Порожній список серверів",
        () => _ = new ServerLoadBalancer(Array.Empty<Server>(), new RoundRobinStrategy()));
    ShowRejectedOperation("Повторення ідентифікаторів",
        () => _ = new ServerLoadBalancer([new Server("A"), new Server("A")], new LeastConnectionsStrategy()));
    ShowRejectedOperation("Закриття за відсутності з'єднань", () => new Server("A").CloseConnection());
}

static void ShowRejectedOperation(string description, Action operation)
{
    try
    {
        operation();
    }
    catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
    {
        Console.WriteLine($"  {description}: {exception.Message}");
    }
}
