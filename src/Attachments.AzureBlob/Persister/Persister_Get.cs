namespace NServiceBus.Attachments.AzureBlob
#if Raw
    .Raw
#endif
    ;

public partial class Persister
{
    /// <inheritdoc />
    public virtual async Task<AttachmentBytes> GetBytes(string messageId, string name, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        var result = await DownloadContent(GetBlob(messageId, name), messageId, name, cancel);
        var attachment = BlobLayout.Read(result.Details.Metadata, messageId, name);
        return new(attachment.Name, result.Content.ToArray(), attachment.Metadata);
    }

    /// <inheritdoc />
    public virtual async Task<MemoryStream> GetMemoryStream(string messageId, string name, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        var result = await DownloadContent(GetBlob(messageId, name), messageId, name, cancel);
        return new(result.Content.ToArray());
    }

    /// <inheritdoc />
    public virtual async Task<AttachmentString> GetString(string messageId, string name, Encoding? encoding = null, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        var result = await DownloadStreaming(GetBlob(messageId, name), messageId, name, cancel);
        await using var content = result.Content;
        var attachment = BlobLayout.Read(result.Details.Metadata, messageId, name);
        var value = await ReadString(content, encoding, attachment.Metadata, cancel);
        return new(attachment.Name, value, attachment.Metadata);
    }

    /// <inheritdoc />
    public virtual async Task<AttachmentStream> GetStream(string messageId, string name, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        var result = await DownloadStreaming(GetBlob(messageId, name), messageId, name, cancel);
        var attachment = BlobLayout.Read(result.Details.Metadata, messageId, name);
        return new(attachment.Name, result.Content, result.Details.ContentLength, attachment.Metadata);
    }

    /// <inheritdoc />
    public virtual async IAsyncEnumerable<AttachmentBytes> GetBytes(string messageId, [EnumeratorCancellation] Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        await foreach (var (item, attachment) in List(BlobLayout.MessagePrefix(messageId), cancel))
        {
            var blob = container.GetBlobClient(item.Name);
            var result = await DownloadContent(blob, attachment.MessageId, attachment.Name, cancel);
            yield return new(attachment.Name, result.Content.ToArray(), attachment.Metadata);
        }
    }

    /// <inheritdoc />
    public virtual async IAsyncEnumerable<AttachmentString> GetStrings(string messageId, Encoding? encoding = null, [EnumeratorCancellation] Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        await foreach (var (item, attachment) in List(BlobLayout.MessagePrefix(messageId), cancel))
        {
            var blob = container.GetBlobClient(item.Name);
            var result = await DownloadStreaming(blob, attachment.MessageId, attachment.Name, cancel);
            await using var content = result.Content;
            var value = await ReadString(content, encoding, attachment.Metadata, cancel);
            yield return new(attachment.Name, value, attachment.Metadata);
        }
    }

    /// <inheritdoc />
    public virtual async IAsyncEnumerable<AttachmentStream> GetStreams(string messageId, [EnumeratorCancellation] Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        await foreach (var (item, attachment) in List(BlobLayout.MessagePrefix(messageId), cancel))
        {
            var blob = container.GetBlobClient(item.Name);
            var result = await DownloadStreaming(blob, attachment.MessageId, attachment.Name, cancel);
            await using var stream = new AttachmentStream(attachment.Name, result.Content, result.Details.ContentLength, attachment.Metadata);
            yield return stream;
        }
    }

    // Detects a byte order mark, the same as reading a file or a SQL column does.
    static async Task<string> ReadString(Stream content, Encoding? encoding, IReadOnlyDictionary<string, string> metadata, Cancel cancel)
    {
        encoding = MetadataSerializer.GetEncoding(encoding, metadata);
        using var reader = new StreamReader(content, encoding, detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(cancel);
    }
}
