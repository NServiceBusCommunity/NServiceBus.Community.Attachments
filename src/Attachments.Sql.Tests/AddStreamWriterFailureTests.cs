[NotInParallel]
public class AddStreamWriterFailureTests
{
    static readonly TestState state = new();

    // A writer that throws fails the save, and the send reports it. The writer's own task has
    // to be observed as well, or the same exception surfaces again later on the finalizer thread
    // as an unobserved task exception, outside the handler that already dealt with it.
    [Test]
    public async Task FailingWriterLeavesNoUnobservedTask()
    {
        state.Failure = null;
        state.Handled.Reset();
        var unobserved = new List<Exception>();
        void OnUnobserved(object? sender, UnobservedTaskExceptionEventArgs arguments)
        {
            if (arguments.Exception.ToString().Contains(TestState.WriterMessage))
            {
                lock (unobserved)
                {
                    unobserved.Add(arguments.Exception);
                }
            }
        }

        await using var database = await Connection.SqlInstance.Build("AddStreamWriterFailure");
        var connectionString = database.ConnectionString;
        var databaseName = new SqlConnectionStringBuilder(connectionString).InitialCatalog;

        var configuration = new EndpointConfiguration("SqlAddStreamWriterFailure");
        SqlConnection NewConnection() => new(connectionString);
        var attachments = configuration.EnableAttachments(NewConnection, TimeToKeep.Default, database: databaseName, table: "Attachments");
        attachments.UseTransportConnectivity();
        configuration.UseSerialization<SystemJsonSerializer>();
        configuration.UsePersistence<LearningPersistence>();
        configuration.DisableRetries();
        configuration.EnableInstallers();
        configuration.PurgeOnStartup(true);
        attachments.DisableCleanupTask();

        var transport = configuration.UseTransport<SqlServerTransport>();
        transport.ConnectionString(connectionString);
        transport.Transactions(TransportTransactionMode.SendsAtomicWithReceive);

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton(state);
        builder.Services.AddNServiceBusEndpoint(configuration);
        using var host = builder.Build();
        await host.StartAsync();
        var session = host.Services.GetRequiredService<IMessageSession>();

        TaskScheduler.UnobservedTaskException += OnUnobserved;
        try
        {
            var sendOptions = new SendOptions();
            sendOptions.RouteToThisEndpoint();
            await session.Send(new InMessage(), sendOptions);

            if (!state.Handled.WaitOne(TimeSpan.FromSeconds(30)))
            {
                await host.StopAsync();
                throw new("TimedOut");
            }

            await host.StopAsync();

            // A faulted task nothing awaited reports itself once it is collected.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= OnUnobserved;
        }

        await Assert.That(state.Failure).IsNotNull();
        await Assert.That(state.Failure!.ToString()).Contains(TestState.WriterMessage);
        await Assert.That(unobserved).IsEmpty();
    }

    class TestState
    {
        public const string WriterMessage = "Writer failed on purpose";
        public Exception? Failure;
        public ManualResetEvent Handled = new(false);
    }

    class InMessage :
        IMessage;

    class OutMessage :
        IMessage;

    class InHandler(TestState state) :
        IHandleMessages<InMessage>
    {
        public async Task Handle(InMessage message, HandlerContext context)
        {
            var replyOptions = new ReplyOptions();
            replyOptions.Attachments().AddStream("output", async _ =>
            {
                await _.WriteAsync(new byte[100]);
                throw new InvalidOperationException(TestState.WriterMessage);
            });

            try
            {
                await context.Reply(new OutMessage(), replyOptions);
            }
            catch (Exception exception)
            {
                state.Failure = exception;
            }

            state.Handled.Set();
        }
    }

    class OutHandler :
        IHandleMessages<OutMessage>
    {
        public Task Handle(OutMessage message, HandlerContext context) =>
            Task.CompletedTask;
    }
}
