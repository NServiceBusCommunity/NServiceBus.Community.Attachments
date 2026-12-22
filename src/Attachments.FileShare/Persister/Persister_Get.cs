namespace NServiceBus.Attachments.FileShare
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
        var attachmentDirectory = GetAttachmentDirectory(messageId, name);
        var dataFile = GetDataFile(attachmentDirectory);
        var bytes = await ReadData(dataFile, messageId, name, cancel);
        return new(name, bytes, LazyMetadata(attachmentDirectory));
    }

    /// <inheritdoc />
    public virtual async Task<MemoryStream> GetMemoryStream(string messageId, string name, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        var attachmentDirectory = GetAttachmentDirectory(messageId, name);
        var dataFile = GetDataFile(attachmentDirectory);
        var bytes = await ReadData(dataFile, messageId, name, cancel);
        return new(bytes);
    }

    /// <inheritdoc />
    public virtual async Task<AttachmentString> GetString(string messageId, string name, Encoding? encoding, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        var attachmentDirectory = GetAttachmentDirectory(messageId, name);
        var dataFile = GetDataFile(attachmentDirectory);
        ThrowIfFileNotFound(dataFile, messageId, name);
        var metadata = await ReadMetadata(attachmentDirectory, cancel);
        encoding = MetadataSerializer.GetEncoding(encoding, metadata);
        var allText = await File.ReadAllTextAsync(dataFile, encoding, cancel);
        return new(name, allText, metadata);
    }

    /// <inheritdoc />
    public virtual Task<AttachmentStream> GetStream(string messageId, string name, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        cancel.ThrowIfCancellationRequested();
        try
        {
            return Task.FromResult(OpenAttachmentStream(messageId, name));
        }
        catch (Exception exception)
        {
            return Task.FromException<AttachmentStream>(exception);
        }
    }

    /// <inheritdoc />
    public virtual async IAsyncEnumerable<AttachmentBytes> GetBytes(string messageId, [EnumeratorCancellation] Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        var messageDirectory = GetMessageDirectory(messageId);
        ThrowIfDirectoryNotFound(messageDirectory, messageId);
        foreach (var attachmentDirectory in Directory.EnumerateDirectories(messageDirectory))
        {
            cancel.ThrowIfCancellationRequested();
            var dataFile = GetDataFile(attachmentDirectory);
            var attachmentName = Directory.GetParent(dataFile)!.Name;
            var bytes = await FileHelpers.ReadBytes(cancel, dataFile);
            yield return new(attachmentName, bytes, LazyMetadata(attachmentDirectory));
        }
    }

    /// <inheritdoc />
    public virtual async IAsyncEnumerable<AttachmentString> GetStrings(string messageId, Encoding? encoding = null, [EnumeratorCancellation] Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        var messageDirectory = GetMessageDirectory(messageId);
        ThrowIfDirectoryNotFound(messageDirectory, messageId);
        encoding = encoding.Default();
        foreach (var attachmentDirectory in Directory.EnumerateDirectories(messageDirectory))
        {
            cancel.ThrowIfCancellationRequested();
            var dataFile = GetDataFile(attachmentDirectory);
            var attachmentName = Directory.GetParent(dataFile)!.Name;
            var metadata = await ReadMetadata(attachmentDirectory, cancel);
            var allText = await File.ReadAllTextAsync(dataFile, encoding, cancel);
            yield return new(attachmentName, allText, metadata);
        }
    }

    /// <inheritdoc />
    public virtual async IAsyncEnumerable<AttachmentStream> GetStreams(string messageId, [EnumeratorCancellation] Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        var messageDirectory = GetMessageDirectory(messageId);
        ThrowIfDirectoryNotFound(messageDirectory, messageId);
        foreach (var attachmentDirectory in Directory.EnumerateDirectories(messageDirectory))
        {
            cancel.ThrowIfCancellationRequested();
            var dataFile = GetDataFile(attachmentDirectory);
            var attachmentName = Directory.GetParent(dataFile)!.Name;
            await using var read = FileHelpers.OpenRead(dataFile);
            yield return new(attachmentName, read, read.Length, LazyMetadata(attachmentDirectory));
        }
    }

    AttachmentStream OpenAttachmentStream(string messageId, string name)
    {
        var attachmentDirectory = GetAttachmentDirectory(messageId, name);
        var dataFile = GetDataFile(attachmentDirectory);
        var read = OpenData(dataFile, messageId, name);
        return new(name, read, read.Length, LazyMetadata(attachmentDirectory));
    }
}