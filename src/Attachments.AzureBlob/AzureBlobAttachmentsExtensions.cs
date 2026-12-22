using Azure.Storage.Blobs;
using NServiceBus.Attachments.AzureBlob;
using NServiceBus.Configuration.AdvancedExtensibility;

namespace NServiceBus;

/// <summary>
/// Extensions to enable and configure attachments.
/// </summary>
public static class AzureBlobAttachmentsExtensions
{
    /// <summary>
    /// Enable Azure Blob Storage attachments for this endpoint.
    /// </summary>
    /// <param name="configuration">The endpoint configuration.</param>
    /// <param name="container">
    /// The container to store attachments in. Use a container that holds only attachments, since purging deletes every attachment in it.
    /// The container is created by the installer, when installers are enabled.
    /// </param>
    /// <param name="timeToKeep">How long to keep attachments. Defaults to <see cref="TimeToKeep.Default"/>.</param>
    public static AttachmentSettings EnableAttachments(
        this EndpointConfiguration configuration,
        BlobContainerClient container,
        GetTimeToKeep? timeToKeep = null)
    {
        ArgumentNullException.ThrowIfNull(container);
        var settings = configuration.GetSettings();
        var attachments = new AttachmentSettings(container, timeToKeep ?? TimeToKeep.Default);
        settings.Set(attachments);
        configuration.EnableFeature<AttachmentFeature>();
        configuration.DisableFeature<AttachmentsUsedWhenNotEnabledFeature>();
        return attachments;
    }
}
