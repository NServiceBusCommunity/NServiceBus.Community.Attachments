using Azure;
using Azure.Storage.Blobs.Models;

namespace NServiceBus.Attachments.AzureBlob
#if Raw
    .Raw
#endif
    ;

public partial class Persister
{
    /// <inheritdoc />
    public virtual Task SaveStream(string messageId, string name, DateTime expiry, Stream stream, IReadOnlyDictionary<string, string>? metadata = null, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        stream.MoveToStart();
        return Save(messageId, name, expiry, stream, metadata, cancel);
    }

    /// <inheritdoc />
    public virtual Task SaveString(string messageId, string name, DateTime expiry, string value, Encoding? encoding = null, IReadOnlyDictionary<string, string>? metadata = null, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        encoding = encoding.Default();
        var dictionary = MetadataSerializer.AppendEncoding(encoding, metadata);
        var stream = new MemoryStream(value.ToBytes(encoding));
        return Save(messageId, name, expiry, stream, dictionary, cancel);
    }

    // The upload is conditioned on the blob not existing, so an existing attachment is never replaced.
    // A stream that is too large for one request is staged in blocks and committed at the end, so a
    // failed upload leaves no attachment behind.
    async Task Save(
        string messageId,
        string name,
        DateTime expiry,
        Stream stream,
        IReadOnlyDictionary<string, string>? metadata,
        Cancel cancel)
    {
        var blob = GetBlob(messageId, name);
        var options = new BlobUploadOptions
        {
            Metadata = BlobLayout.BuildMetadata(messageId, name, DateTime.UtcNow, expiry, metadata),
            Conditions = IfNotExists()
        };
        try
        {
            await blob.UploadAsync(stream, options, cancel);
        }
        catch (RequestFailedException exception) when (IsAlreadyExists(exception))
        {
            throw AlreadyExists(messageId, name, exception);
        }
    }

    /// <summary>
    /// Open a writable <see cref="Stream"/> for an attachment. The caller writes data and disposes the
    /// stream to commit. Used by the immediate-write API to stream straight to the blob during handler
    /// execution rather than via the deferred outgoing pipeline.
    /// An empty blob, with the attachment's metadata, exists from when the stream is opened until it is committed.
    /// </summary>
    public virtual async Task<Stream> OpenSaveStream(
        string messageId,
        string name,
        DateTime expiry,
        IReadOnlyDictionary<string, string>? metadata = null,
        Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);

        var blob = GetBlob(messageId, name);
        var options = new BlobOpenWriteOptions
        {
            Metadata = BlobLayout.BuildMetadata(messageId, name, DateTime.UtcNow, expiry, metadata),
            OpenConditions = IfNotExists()
        };
        try
        {
            return await blob.OpenWriteAsync(overwrite: true, options, cancel);
        }
        catch (RequestFailedException exception) when (IsAlreadyExists(exception))
        {
            throw AlreadyExists(messageId, name, exception);
        }
    }
}
