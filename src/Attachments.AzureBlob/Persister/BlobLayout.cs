using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace NServiceBus.Attachments.AzureBlob
#if Raw
    .Raw
#endif
    ;

// How an attachment maps to a blob.
//
// Each attachment is one block blob named "{messageId}/{name}". Both segments are lower cased, so
// lookups are case insensitive like the other stores, and URL escaped, so a '/' or a trailing '.'
// in either cannot change the path. The original values, and everything else about the attachment,
// are kept in the blob's own metadata. That way the data and its description are written in the same
// request: there is never an attachment without its expiry, or a half written attachment.
static class BlobLayout
{
    const string messageIdKey = "messageid";
    const string nameKey = "name";
    const string createdKey = "created";
    const string expiryKey = "expiry";
    const string metadataKey = "metadata";

    // Azure caps the names and values of a blob's metadata at 8 KiB in total.
    const int maxMetadataSize = 8 * 1024;

    public static string BlobName(string messageId, string name) =>
        $"{Escape(messageId)}/{Escape(name)}";

    public static string MessagePrefix(string messageId) =>
        $"{Escape(messageId)}/";

    static string Escape(string value) =>
        Uri.EscapeDataString(value.ToLowerInvariant())
            .Replace(".", "%2E");

    public static Dictionary<string, string> BuildMetadata(
        string messageId,
        string name,
        DateTime created,
        DateTime expiry,
        IReadOnlyDictionary<string, string>? metadata)
    {
        var blobMetadata = new Dictionary<string, string>
        {
            [messageIdKey] = Uri.EscapeDataString(messageId),
            [nameKey] = Uri.EscapeDataString(name),
            [createdKey] = FormatDate(created),
            [expiryKey] = FormatDate(expiry)
        };
        if (metadata is not null)
        {
            blobMetadata[metadataKey] = Uri.EscapeDataString(MetadataSerializer.Serialize(metadata)!);
        }

        ThrowIfTooLarge(messageId, name, blobMetadata);
        return blobMetadata;
    }

    // The metadata for a copy of an attachment: everything is kept apart from who it belongs to.
    public static Dictionary<string, string> CopyMetadata(
        IDictionary<string, string> source,
        string targetMessageId,
        string targetName)
    {
        var blobMetadata = new Dictionary<string, string>(source, StringComparer.OrdinalIgnoreCase)
        {
            [messageIdKey] = Uri.EscapeDataString(targetMessageId),
            [nameKey] = Uri.EscapeDataString(targetName)
        };
        ThrowIfTooLarge(targetMessageId, targetName, blobMetadata);
        return blobMetadata;
    }

    static void ThrowIfTooLarge(string messageId, string name, Dictionary<string, string> blobMetadata)
    {
        var size = blobMetadata.Sum(_ => _.Key.Length + _.Value.Length);
        if (size <= maxMetadataSize)
        {
            return;
        }

        throw new ArgumentException($"Attachment metadata is too large. Azure Blob Storage allows {maxMetadataSize} bytes of metadata per blob, and this attachment needs {size} once encoded. MessageId:{messageId}, Name:{name}");
    }

    // Blobs written by something other than the persister have no expiry, so they are not attachments
    // and are left alone.
    public static bool TryRead(
        IDictionary<string, string>? blobMetadata,
        [NotNullWhen(true)] out StoredAttachment? attachment)
    {
        if (blobMetadata is null ||
            !blobMetadata.TryGetValue(messageIdKey, out var messageId) ||
            !blobMetadata.TryGetValue(nameKey, out var name) ||
            !blobMetadata.TryGetValue(expiryKey, out var expiry))
        {
            attachment = null;
            return false;
        }

        var created = blobMetadata.TryGetValue(createdKey, out var createdValue) ? ParseDate(createdValue) : DateTime.MinValue;
        attachment = new(
            MessageId: Uri.UnescapeDataString(messageId),
            Name: Uri.UnescapeDataString(name),
            Created: created,
            Expiry: ParseDate(expiry),
            Metadata: ReadUserMetadata(blobMetadata));
        return true;
    }

    // Reads an attachment that was fetched by message id and name, so is known to be one.
    public static StoredAttachment Read(IDictionary<string, string> blobMetadata, string messageId, string name)
    {
        if (TryRead(blobMetadata, out var attachment))
        {
            return attachment;
        }

        return new(messageId, name, DateTime.MinValue, DateTime.MaxValue, ReadUserMetadata(blobMetadata));
    }

    static IReadOnlyDictionary<string, string> ReadUserMetadata(IDictionary<string, string> blobMetadata)
    {
        if (blobMetadata.TryGetValue(metadataKey, out var json))
        {
            return MetadataSerializer.Deserialize(Uri.UnescapeDataString(json));
        }

        return MetadataSerializer.EmptyMetadata;
    }

    static string FormatDate(DateTime value) =>
        value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    static DateTime ParseDate(string value) =>
        DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}

record StoredAttachment(
    string MessageId,
    string Name,
    DateTime Created,
    DateTime Expiry,
    IReadOnlyDictionary<string, string> Metadata);
