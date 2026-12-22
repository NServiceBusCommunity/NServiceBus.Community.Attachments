using NServiceBus.Attachments.AzureBlob;
using NServiceBus.Installation;
using NServiceBus.Settings;

// Creates the container when installers are enabled. Endpoints that can not create containers, for
// example ones that connect with a SAS scoped to the container, use AttachmentSettings.DisableInstaller.
class ContainerInstaller(IReadOnlySettings settings) :
    INeedToInstallSomething
{
    AttachmentSettings? settings = settings.GetOrDefault<AttachmentSettings?>();

    public async Task Install(string identity, Cancel cancel = default)
    {
        if (settings == null || settings.InstallerDisabled)
        {
            return;
        }

        await settings.Container.CreateIfNotExistsAsync(cancellationToken: cancel);
    }
}
