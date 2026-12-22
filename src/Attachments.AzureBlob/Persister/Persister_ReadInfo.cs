namespace NServiceBus.Attachments.AzureBlob
#if Raw
    .Raw
#endif
    ;

public partial class Persister
{
    /// <inheritdoc />
    public virtual IAsyncEnumerable<AttachmentInfo> ReadAllInfo(Cancel cancel = default) =>
        ReadInfo(null, cancel);

    /// <inheritdoc />
    public virtual async IAsyncEnumerable<string> ReadAllMessageNames(string messageId, [EnumeratorCancellation] Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        await foreach (var (_, attachment) in List(BlobLayout.MessagePrefix(messageId), cancel))
        {
            yield return attachment.Name;
        }
    }

    /// <inheritdoc />
    public virtual IAsyncEnumerable<AttachmentInfo> ReadAllMessageInfo(string messageId, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        return ReadInfo(BlobLayout.MessagePrefix(messageId), cancel);
    }

    async IAsyncEnumerable<AttachmentInfo> ReadInfo(string? prefix, [EnumeratorCancellation] Cancel cancel)
    {
        await foreach (var (_, attachment) in List(prefix, cancel))
        {
            yield return new(
                messageId: attachment.MessageId,
                name: attachment.Name,
                created: attachment.Created,
                expiry: attachment.Expiry,
                metadata: attachment.Metadata);
        }
    }
}
