using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace NServiceBus.Attachments.AzureBlob
#if Raw
    .Raw
#endif
    ;

/// <summary>
/// Raw access to manipulating attachments outside of the context of the NServiceBus pipeline.
/// </summary>
/// <remarks>
/// Each attachment is stored as a block blob in <see cref="BlobContainerClient" />.
/// The container should be used only for attachments: <see cref="PurgeItems" /> deletes every attachment in it.
/// </remarks>
public partial class Persister :
    IPersister
{
    BlobContainerClient container;

    /// <summary>
    /// Instantiate a new instance of <see cref="Persister" />.
    /// </summary>
    /// <param name="container">The container to store attachments in. It must already exist.</param>
    public Persister(BlobContainerClient container)
    {
        ArgumentNullException.ThrowIfNull(container);
        this.container = container;
    }

    BlobClient GetBlob(string messageId, string name) =>
        container.GetBlobClient(BlobLayout.BlobName(messageId, name));

    async IAsyncEnumerable<(BlobItem Item, StoredAttachment Attachment)> List(
        string? prefix,
        [EnumeratorCancellation] Cancel cancel)
    {
        var options = new GetBlobsOptions
        {
            Traits = BlobTraits.Metadata,
            Prefix = prefix
        };
        await foreach (var item in container.GetBlobsAsync(options, cancel))
        {
            if (BlobLayout.TryRead(item.Metadata, out var attachment))
            {
                yield return (item, attachment);
            }
        }
    }

    static async Task<BlobDownloadStreamingResult> DownloadStreaming(BlobClient blob, string messageId, string name, Cancel cancel)
    {
        try
        {
            var response = await blob.DownloadStreamingAsync(new BlobDownloadOptions(), cancel);
            return response.Value;
        }
        catch (RequestFailedException exception) when (IsNotFound(exception))
        {
            throw NotFound(messageId, name, exception);
        }
    }

    static async Task<BlobDownloadResult> DownloadContent(BlobClient blob, string messageId, string name, Cancel cancel)
    {
        try
        {
            var response = await blob.DownloadContentAsync(cancel);
            return response.Value;
        }
        catch (RequestFailedException exception) when (IsNotFound(exception))
        {
            throw NotFound(messageId, name, exception);
        }
    }

    static BlobRequestConditions IfNotExists() =>
        new()
        {
            IfNoneMatch = ETag.All
        };

    static bool IsNotFound(RequestFailedException exception) =>
        exception.ErrorCode == BlobErrorCode.BlobNotFound.ToString();

    // A write conditioned on the blob not existing fails with one of these when it does.
    static bool IsAlreadyExists(RequestFailedException exception)
    {
        var errorCode = exception.ErrorCode;
        return errorCode == BlobErrorCode.BlobAlreadyExists.ToString() ||
               errorCode == BlobErrorCode.ConditionNotMet.ToString() ||
               errorCode == BlobErrorCode.TargetConditionNotMet.ToString();
    }

    static Exception NotFound(string messageId, string name, Exception inner) =>
        new($"Could not find attachment. MessageId:{messageId}, Name:{name}", inner);

    static Exception AlreadyExists(string messageId, string name, Exception inner) =>
        new($"Attachment already exists. MessageId:{messageId}, Name:{name}", inner);
}
