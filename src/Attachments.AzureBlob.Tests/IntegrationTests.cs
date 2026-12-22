using TUnit.Core.Interfaces;

public class ParallelLimit4 : IParallelLimit
{
    public int Limit => 4;
}

[ParallelLimiter<ParallelLimit4>]
public class IntegrationTests :
    IDisposable
{
    static ManualResetEvent resetEvent = new(false);

    [Test]
    public async Task Run()
    {
        var configuration = new EndpointConfiguration("AzureBlobIntegrationTests");
        configuration.UsePersistence<LearningPersistence>();
        configuration.UseTransport<LearningTransport>();
        configuration.EnableAttachments(await Containers.Build("IntegrationTests"), TimeToKeep.Default);
        configuration.UseSerialization<SystemJsonSerializer>();
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton(resetEvent);
        builder.Services.AddNServiceBusEndpoint(configuration);
        using var host = builder.Build();
        await host.StartAsync();
        var session = host.Services.GetRequiredService<IMessageSession>();
        await SendStartMessage(session);
        // A failed assertion in a handler means the reply is never handled, so wait for a bounded time.
        var replied = resetEvent.WaitOne(TimeSpan.FromSeconds(60));
        await host.StopAsync();
        await Assert.That(replied).IsTrue();
    }

    public void Dispose() =>
        resetEvent.Dispose();

    static Task SendStartMessage(IMessageSession session)
    {
        var sendOptions = new SendOptions();
        sendOptions.RouteToThisEndpoint();
        var attachment = sendOptions.Attachments();
        attachment.AddStream(WriteContent);
        attachment.AddStream(
            "withMetadata",
            WriteContent,
            metadata: new Dictionary<string, string>
            {
                {
                    "key", "value"
                }
            });
        attachment.Add(async appendAttachment =>
        {
            await appendAttachment("viaAttachmentFactory1", GetStream());
            await appendAttachment("viaAttachmentFactory2", GetStream());
        });
        return session.Send(new SendMessage(), sendOptions);
    }

    static async Task WriteContent(Stream stream)
    {
        await using var writer = new StreamWriter(stream, leaveOpen: true);
        await writer.WriteAsync("content");
    }

    static Stream GetStream()
    {
        var stream = new MemoryStream();
        var writer = new StreamWriter(stream);
        writer.Write("content");
        writer.Flush();
        stream.Position = 0;
        return stream;
    }

    class SendHandler :
        IHandleMessages<SendMessage>
    {
        public async Task Handle(SendMessage message, HandlerContext context)
        {
            var incomingAttachments = context.Attachments();
            var withAttachment = await incomingAttachments.GetBytes("withMetadata", context.CancellationToken);
            await Assert.That(withAttachment.Metadata["key"]).IsEqualTo("value");
            var replyOptions = new ReplyOptions();
            var outgoingAttachment = replyOptions.Attachments();
            outgoingAttachment.AddStream(async stream =>
            {
                await using var source = await incomingAttachments.GetStream();
                await source.CopyToAsync(stream);
            });
            outgoingAttachment.DuplicateIncoming("withMetadata", "copied");
            await context.Reply(new ReplyMessage(), replyOptions);
            var attachmentInfos = await incomingAttachments.GetMetadata(context.CancellationToken).ToAsyncList();
            await Assert.That(attachmentInfos.Count).IsEqualTo(4);
        }
    }

    class ReplyHandler :
        IHandleMessages<ReplyMessage>
    {
        public async Task Handle(ReplyMessage message, HandlerContext context)
        {
            await using var memoryStream = new MemoryStream();
            var incomingAttachment = context.Attachments();
            await incomingAttachment.CopyTo(memoryStream, context.CancellationToken);
            memoryStream.Position = 0;
            var buffer = memoryStream.GetBuffer();
            Debug.WriteLine(buffer);
            await Assert.That(Encoding.UTF8.GetString(memoryStream.ToArray())).IsEqualTo("content");
            var duplicated = await incomingAttachment.GetString("copied", null, context.CancellationToken);
            await Assert.That(duplicated.Value).IsEqualTo("content");
            await Assert.That(duplicated.Metadata["key"]).IsEqualTo("value");
            var attachmentInfos = await incomingAttachment.GetMetadata(context.CancellationToken).ToAsyncList();
            await Assert.That(attachmentInfos.Count).IsEqualTo(2);
            resetEvent.Set();
        }
    }

    class SendMessage :
        IMessage;

    class ReplyMessage :
        IMessage;
}
