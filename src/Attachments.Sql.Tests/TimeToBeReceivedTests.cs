[NotInParallel]
public class TimeToBeReceivedTests
{
    static CountdownEvent received = new(2);

    [Test]
    public async Task PassedToTimeToKeep()
    {
        received.Reset();

        await using var database = await Connection.SqlInstance.Build("TimeToBeReceivedTests");
        var connectionString = database.ConnectionString;
        var databaseName = new SqlConnectionStringBuilder(connectionString).InitialCatalog;

        var configuration = new EndpointConfiguration("SqlTimeToBeReceivedTests");
        SqlConnection NewConnection() => new(connectionString);
        var attachmentSettings = configuration.EnableAttachments(NewConnection, TimeToKeep.Default, database: databaseName, table: "Attachments");
        attachmentSettings.DisableCleanupTask();
        configuration.UseSerialization<SystemJsonSerializer>();
        configuration.UsePersistence<LearningPersistence>();
        configuration.DisableRetries();
        configuration.EnableInstallers();
        configuration.PurgeOnStartup(true);
        var transport = configuration.UseTransport<LearningTransport>();
        transport.StorageDirectory(Path.Combine(Path.GetTempPath(), "SqlTimeToBeReceivedTests"));
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddNServiceBusEndpoint(configuration);
        using var host = builder.Build();
        await host.StartAsync();
        var session = host.Services.GetRequiredService<IMessageSession>();

        TimeSpan? withTimeToBeReceived = null;
        await Send(session, new MessageWithTimeToBeReceived(), _ => withTimeToBeReceived = _);
        TimeSpan? withoutTimeToBeReceived = TimeSpan.MaxValue;
        await Send(session, new MessageWithoutTimeToBeReceived(), _ => withoutTimeToBeReceived = _);

        if (!received.Wait(TimeSpan.FromSeconds(20)))
        {
            throw new("TimedOut");
        }

        await host.StopAsync();

        await Assert.That(withTimeToBeReceived).IsEqualTo(TimeSpan.FromMinutes(10));
        await Assert.That(withoutTimeToBeReceived).IsNull();
    }

    static Task Send(IMessageSession session, object message, Action<TimeSpan?> capture)
    {
        var sendOptions = new SendOptions();
        sendOptions.RouteToThisEndpoint();
        sendOptions.Attachments()
            .AddBytes(
                "bytes",
                [1],
                timeToKeep: _ =>
                {
                    capture(_);
                    return TimeSpan.FromHours(1);
                });
        return session.Send(message, sendOptions);
    }

    [TimeToBeReceived("00:10:00")]
    class MessageWithTimeToBeReceived :
        IMessage;

    class MessageWithoutTimeToBeReceived :
        IMessage;

    class Handler :
        IHandleMessages<MessageWithTimeToBeReceived>,
        IHandleMessages<MessageWithoutTimeToBeReceived>
    {
        public Task Handle(MessageWithTimeToBeReceived message, HandlerContext context)
        {
            received.Signal();
            return Task.CompletedTask;
        }

        public Task Handle(MessageWithoutTimeToBeReceived message, HandlerContext context)
        {
            received.Signal();
            return Task.CompletedTask;
        }
    }
}
