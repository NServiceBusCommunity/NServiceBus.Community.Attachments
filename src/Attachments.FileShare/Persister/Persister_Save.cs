namespace NServiceBus.Attachments.FileShare
#if Raw
    .Raw
#endif
    ;

public partial class Persister
{
    public virtual Task SaveStream(string messageId, string name, DateTime expiry, Stream stream, IReadOnlyDictionary<string, string>? metadata = null, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        stream.MoveToStart();
        return Save(
            messageId,
            name,
            expiry,
            metadata,
            StreamBufferSize(stream),
            (fileStream, cancel) => stream.CopyToAsync(fileStream, cancel),
            cancel);
    }

    static int StreamBufferSize(Stream stream)
    {
        // A stream of known length is copied in large writes, or a single write for a
        // MemoryStream, so a file buffer would only add an allocation
        if (stream.CanSeek)
        {
            return FileHelpers.Unbuffered;
        }

        // Reads from a stream such as a pipe can return small pieces, so batch the writes
        return FileHelpers.WriteBufferSize;
    }

    public virtual Task SaveString(string messageId, string name, DateTime expiry, string value, Encoding? encoding = null, IReadOnlyDictionary<string, string>? metadata = null, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        encoding = encoding.Default();
        var dictionary = MetadataSerializer.AppendEncoding(encoding, metadata);
        return Save(
            messageId,
            name,
            expiry,
            dictionary,
            StringBufferSize(value, encoding),
            async (fileStream, _)  =>
            {
                await using var writer = fileStream.BuildLeaveOpenWriter(encoding);
                await writer.WriteAsync(value);
            },
            cancel);
    }

    static int StringBufferSize(string value, Encoding encoding)
    {
        // The writer flushes in small pieces, so batch them, but in no more than a small string needs
        if (value.Length < FileHelpers.WriteBufferSize / 4)
        {
            return encoding.Preamble.Length + encoding.GetMaxByteCount(value.Length);
        }

        return FileHelpers.WriteBufferSize;
    }

    async Task Save(
        string messageId,
        string? name,
        DateTime expiry,
        IReadOnlyDictionary<string, string>? metadata,
        int bufferSize,
        Func<FileStream, Cancel, Task> action,
        Cancel cancel = default)
    {
        name ??= "default";

        await using var fileStream = await Create(messageId, name, expiry, metadata, bufferSize, cancel);
        await action(fileStream, cancel);
    }

    public virtual async Task<Stream> OpenSaveStream(
        string messageId,
        string name,
        DateTime expiry,
        IReadOnlyDictionary<string, string>? metadata = null,
        Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);

        // The caller's writes can be any size, so batch them
        return await Create(messageId, name, expiry, metadata, FileHelpers.WriteBufferSize, cancel);
    }

    async Task<FileStream> Create(
        string messageId,
        string name,
        DateTime expiry,
        IReadOnlyDictionary<string, string>? metadata,
        int bufferSize,
        Cancel cancel)
    {
        var attachmentDirectory = GetAttachmentDirectory(messageId, name);
        Directory.CreateDirectory(attachmentDirectory);
        var dataFile = GetDataFile(attachmentDirectory);

        // Created first, since it is what detects an existing attachment
        var fileStream = CreateData(attachmentDirectory, dataFile, messageId, name, bufferSize);
        try
        {
            expiry = expiry.ToUniversalTime();
            var expiryFile = Path.Combine(attachmentDirectory, $"{expiry:yyyy-MM-ddTHHmm}.expiry");
            await using (File.Create(expiryFile))
            {
            }

            await WriteMetadata(attachmentDirectory, metadata, cancel);
            return fileStream;
        }
        catch
        {
            await fileStream.DisposeAsync();
            throw;
        }
    }
}
