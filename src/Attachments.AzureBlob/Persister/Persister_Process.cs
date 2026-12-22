namespace NServiceBus.Attachments.AzureBlob
#if Raw
    .Raw
#endif
    ;

public partial class Persister
{
    /// <inheritdoc />
    public virtual async Task ProcessStreams(string messageId, Func<AttachmentStream, Cancel, Task> action, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        await foreach (var (item, attachment) in List(BlobLayout.MessagePrefix(messageId), cancel))
        {
            var blob = container.GetBlobClient(item.Name);
            var result = await DownloadStreaming(blob, attachment.MessageId, attachment.Name, cancel);
            await using var stream = new AttachmentStream(attachment.Name, result.Content, result.Details.ContentLength, attachment.Metadata);
            await action(stream, cancel);
        }
    }

    /// <inheritdoc />
    public virtual async Task ProcessStream(string messageId, string name, Func<AttachmentStream, Cancel, Task> action, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        var result = await DownloadStreaming(GetBlob(messageId, name), messageId, name, cancel);
        var attachment = BlobLayout.Read(result.Details.Metadata, messageId, name);
        await using var stream = new AttachmentStream(attachment.Name, result.Content, result.Details.ContentLength, attachment.Metadata);
        await action(stream, cancel);
    }
}
