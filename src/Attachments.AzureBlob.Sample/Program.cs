using Azure.Storage.Blobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NServiceBus.Attachments.AzureBlob;

// Uses Azurite, the local Azure Storage emulator: https://learn.microsoft.com/azure/storage/common/storage-use-azurite
var container = new BlobContainerClient("UseDevelopmentStorage=true", "attachments");

var configuration = new EndpointConfiguration("Attachments.AzureBlob.Sample");
configuration.EnableInstallers();
configuration.UsePersistence<LearningPersistence>();
configuration.UseTransport<LearningTransport>();
configuration.AuditProcessedMessagesTo("audit");
configuration.EnableAttachments(container, TimeToKeep.Default);
configuration.UseSerialization<SystemJsonSerializer>();
var builder = Host.CreateApplicationBuilder();
builder.Services.AddNServiceBusEndpoint(configuration);
using var host = builder.Build();
await host.StartAsync();
var session = host.Services.GetRequiredService<IMessageSession>();
await SendMessage(session);
Console.WriteLine("Press any key to stop program");
Console.ReadKey();
await host.StopAsync();

static Task SendMessage(IMessageSession session)
{
    var sendOptions = new SendOptions();
    sendOptions.RouteToThisEndpoint();
    var attachments = sendOptions.Attachments();
    attachments.AddString(name: "foo", value: "content");
    return session.Send(new MyMessage(), sendOptions);
}
