using Microsoft.Extensions.DependencyInjection;
using NServiceBus.Attachments.AzureBlob;
using NServiceBus.Features;
using NServiceBus.Logging;

class AttachmentFeature :
    Feature
{
    static ILog log = LogManager.GetLogger("AttachmentFeature");

    protected override void Setup(FeatureConfigurationContext context)
    {
        var settings = context.Settings.Get<AttachmentSettings>();

        var pipeline = context.Pipeline;
        var persister = new Persister(settings.Container);
        pipeline.Register(new ReceiveRegistration(persister));
        pipeline.Register(new SendRegistration(persister, settings.TimeToKeep));

        if (!settings.InstallerDisabled)
        {
            context.AddInstaller<ContainerInstaller>();
        }

        if (context.Settings.PurgeOnStartup())
        {
            context.RegisterStartupTask(_ => new PurgeTask(persister));
        }

        if (settings.RunCleanTask)
        {
            context.RegisterStartupTask(services => CreateCleaner(persister, services));
        }
    }

    static Cleaner CreateCleaner(IPersister persister, IServiceProvider services) =>
        new(
            async token =>
            {
                var count = await persister.CleanupItemsOlderThan(DateTime.UtcNow, token);
                if (count != 0)
                {
                    log.Debug($"Deleted {count} attachments during cleanup");
                }
            },
            criticalError: services.GetRequiredService<CriticalError>().Raise,
            frequencyToRunCleanup: TimeSpan.FromHours(1),
            timer: new AsyncTimer());
}
