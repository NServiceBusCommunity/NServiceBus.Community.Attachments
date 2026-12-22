using Azure.Storage.Blobs.Models;

namespace NServiceBus.Attachments.AzureBlob
#if Raw
    .Raw
#endif
    ;

public partial class Persister
{
    /// <inheritdoc />
    public virtual Task<int> DeleteAttachments(string messageId, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        return DeleteWhere(BlobLayout.MessagePrefix(messageId), _ => true, cancel);
    }

    /// <inheritdoc />
    public virtual Task<int> CleanupItemsOlderThan(DateTime dateTime, Cancel cancel = default)
    {
        var cutoff = dateTime.ToUniversalTime();
        return DeleteWhere(null, _ => _.Expiry < cutoff, cancel);
    }

    /// <inheritdoc />
    public virtual Task<int> PurgeItems(Cancel cancel = default) =>
        DeleteWhere(null, _ => true, cancel);

    async Task<int> DeleteWhere(string? prefix, Func<StoredAttachment, bool> match, Cancel cancel)
    {
        var count = 0;
        await foreach (var (item, attachment) in List(prefix, cancel))
        {
            if (!match(attachment))
            {
                continue;
            }

            var response = await container.DeleteBlobIfExistsAsync(item.Name, DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: cancel);
            if (response.Value)
            {
                count++;
            }
        }

        return count;
    }
}
