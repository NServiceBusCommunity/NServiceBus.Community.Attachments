using System.Text.Json;
using System.Text.Json.Serialization;

[NotInParallel]
public partial class JsonTests
{
    static ManualResetEvent resetEvent = new(false);
    static Order? received;
    static Order? receivedWithTypeInfo;
    static Order? receivedForMessage;
    static Order order = new("order1", 12.5m, new("Kim"));

    [Test]
    public async Task RoundTrip()
    {
        received = null;
        receivedWithTypeInfo = null;
        receivedForMessage = null;
        resetEvent.Reset();

        await using var database = await Connection.SqlInstance.Build("JsonTests");
        var connectionString = database.ConnectionString;
        var databaseName = new SqlConnectionStringBuilder(connectionString).InitialCatalog;

        var configuration = new EndpointConfiguration("SqlJsonTests");
        SqlConnection NewConnection() => new(connectionString);
        var attachmentSettings = configuration.EnableAttachments(NewConnection, TimeToKeep.Default, database: databaseName, table: "Attachments");
        attachmentSettings.DisableCleanupTask();
        configuration.UseSerialization<SystemJsonSerializer>();
        configuration.UsePersistence<LearningPersistence>();
        configuration.DisableRetries();
        configuration.EnableInstallers();
        configuration.PurgeOnStartup(true);
        var transport = configuration.UseTransport<LearningTransport>();
        transport.StorageDirectory(Path.Combine(Path.GetTempPath(), "SqlJsonTests"));
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton(resetEvent);
        builder.Services.AddNServiceBusEndpoint(configuration);
        using var host = builder.Build();
        await host.StartAsync();
        var session = host.Services.GetRequiredService<IMessageSession>();

        var sendOptions = new SendOptions();
        sendOptions.RouteToThisEndpoint();
        var attachments = sendOptions.Attachments();
        attachments.AddJson("order", order);
        attachments.AddJson("orderWithTypeInfo", order, Context.Default.Order);
        await session.Send(new JsonMessage(), sendOptions);

        if (!resetEvent.WaitOne(TimeSpan.FromSeconds(20)))
        {
            throw new("TimedOut");
        }

        await host.StopAsync();

        await Assert.That(received).IsEqualTo(order);
        await Assert.That(receivedWithTypeInfo).IsEqualTo(order);
        await Assert.That(receivedForMessage).IsEqualTo(order);
    }

    [Test]
    public async Task ReadFromStub()
    {
        var attachments = new StubMessageAttachments();
        attachments.AddAttachment("order", JsonSerializer.Serialize(order), Encoding.UTF8);

        await Assert.That(await attachments.GetJson<Order>("order")).IsEqualTo(order);
        await Assert.That(await attachments.GetJson("order", Context.Default.Order)).IsEqualTo(order);
    }

    public record Order(string Id, decimal Total, Customer Customer);

    public record Customer(string Name);

    [JsonSerializable(typeof(Order))]
    partial class Context : JsonSerializerContext;

    class JsonMessage :
        IMessage;

    class JsonHandler :
        IHandleMessages<JsonMessage>
    {
        public async Task Handle(JsonMessage message, HandlerContext context)
        {
            var attachments = context.Attachments();
            var cancel = context.CancellationToken;
            received = await attachments.GetJson<Order>("order", cancel: cancel);
            receivedWithTypeInfo = await attachments.GetJson("orderWithTypeInfo", Context.Default.Order, cancel);
            receivedForMessage = await attachments.GetJsonForMessage<Order>(context.MessageId, "order", cancel: cancel);
            resetEvent.Set();
        }
    }
}
