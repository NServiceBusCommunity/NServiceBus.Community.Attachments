using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace NServiceBus.Attachments.AzureBlob
#if Raw
    .Raw
#endif
    ;

public partial class Persister
{
    /// <inheritdoc />
    public virtual async Task<IReadOnlyList<string>> Duplicate(string sourceMessageId, string targetMessageId, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(sourceMessageId);
        Guard.AgainstNullOrEmpty(targetMessageId);
        var names = new List<string>();
        await foreach (var (item, attachment) in List(BlobLayout.MessagePrefix(sourceMessageId), cancel))
        {
            var source = container.GetBlobClient(item.Name);
            await Copy(source, item.Metadata, targetMessageId, attachment.Name, cancel);
            names.Add(attachment.Name);
        }

        return names;
    }

    /// <inheritdoc />
    public virtual Task Duplicate(string sourceMessageId, string name, string targetMessageId, Cancel cancel = default) =>
        Duplicate(sourceMessageId, name, targetMessageId, name, cancel);

    /// <inheritdoc />
    public virtual async Task Duplicate(string sourceMessageId, string name, string targetMessageId, string targetName, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(sourceMessageId);
        Guard.AgainstNullOrEmpty(targetMessageId);
        Guard.AgainstNullOrEmpty(targetName);
        Guard.AgainstNullOrEmpty(name);
        var source = GetBlob(sourceMessageId, name);
        BlobProperties properties;
        try
        {
            properties = await source.GetPropertiesAsync(cancellationToken: cancel);
        }
        catch (RequestFailedException exception) when (IsNotFound(exception))
        {
            throw NotFound(sourceMessageId, name, exception);
        }

        await Copy(source, properties.Metadata, targetMessageId, targetName, cancel);
    }

    // A server side copy, so the data does not pass through the endpoint. The copy keeps the source's
    // created, expiry and metadata, and is conditioned on the target not existing.
    async Task Copy(BlobClient source, IDictionary<string, string> sourceMetadata, string targetMessageId, string targetName, Cancel cancel)
    {
        var target = GetBlob(targetMessageId, targetName);
        var options = new BlobCopyFromUriOptions
        {
            Metadata = BlobLayout.CopyMetadata(sourceMetadata, targetMessageId, targetName),
            DestinationConditions = IfNotExists()
        };
        try
        {
            var operation = await target.StartCopyFromUriAsync(source.Uri, options, cancel);
            await operation.WaitForCompletionAsync(cancel);
        }
        catch (RequestFailedException exception) when (IsAlreadyExists(exception))
        {
            throw AlreadyExists(targetMessageId, targetName, exception);
        }
    }
}
