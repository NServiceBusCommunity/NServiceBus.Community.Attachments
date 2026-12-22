using NServiceBus.Attachments.AzureBlob;
using NServiceBus.Features;
using NServiceBus.Logging;

class PurgeTask(IPersister persister) :
    FeatureStartupTask
{
    static ILog log = LogManager.GetLogger("AttachmentPurgeTask");

    protected override async Task OnStart(IMessageSession session, Cancel cancel = default)
    {
        var count = await persister.PurgeItems(cancel);
        log.Debug($"Deleted {count} attachments");
    }

    protected override Task OnStop(IMessageSession session, Cancel cancel = default) =>
        Task.CompletedTask;
}
