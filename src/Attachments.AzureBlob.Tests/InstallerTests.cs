[NotInParallel]
public class InstallerTests
{
    // Each run uses a new container name. Azure keeps a deleted container's name reserved for a while,
    // so deleting and recreating the same container would fail.
    [Test]
    public async Task CreatesContainer()
    {
        var container = await Containers.Get($"InstallerTests-Created-{Guid.NewGuid():N}");
        try
        {
            await RunEndpoint(container, disableInstaller: false);
            var exists = await container.ExistsAsync();
            await Assert.That(exists.Value).IsTrue();
        }
        finally
        {
            await container.DeleteIfExistsAsync();
        }
    }

    [Test]
    public async Task DisableInstaller()
    {
        var container = await Containers.Get($"InstallerTests-Disabled-{Guid.NewGuid():N}");
        await RunEndpoint(container, disableInstaller: true);
        var exists = await container.ExistsAsync();
        await Assert.That(exists.Value).IsFalse();
    }

    static async Task RunEndpoint(BlobContainerClient container, bool disableInstaller)
    {
        var configuration = new EndpointConfiguration("AzureBlobInstallerTests");
        configuration.UsePersistence<LearningPersistence>();
        configuration.UseTransport<LearningTransport>();
        configuration.UseSerialization<SystemJsonSerializer>();
        configuration.EnableInstallers();
        var attachments = configuration.EnableAttachments(container, TimeToKeep.Default);
        attachments.DisableCleanupTask();
        if (disableInstaller)
        {
            attachments.DisableInstaller();
        }

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddNServiceBusEndpoint(configuration);
        using var host = builder.Build();
        await host.StartAsync();
        await host.StopAsync();
    }
}
