using Azure.Storage.Blobs;

namespace NServiceBus.Attachments.AzureBlob;

/// <summary>
/// All settings for attachments
/// </summary>
public partial class AttachmentSettings
{
    internal BlobContainerClient Container;
    internal bool InstallerDisabled;

    internal AttachmentSettings(BlobContainerClient container, GetTimeToKeep timeToKeep)
    {
        Container = container;
        TimeToKeep = timeToKeep;
    }

    /// <summary>
    /// Disable the installer that creates the blob container.
    /// </summary>
    public void DisableInstaller() =>
        InstallerDisabled = true;
}
