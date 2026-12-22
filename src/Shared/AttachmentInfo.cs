namespace NServiceBus.Attachments
#if FileShare
.FileShare
#elif Sql
.Sql
#elif AzureBlob
.AzureBlob
#endif
#if Raw
.Raw
#endif
;

/// <summary>
/// Information about an attachment.
/// </summary>
public class AttachmentInfo
{
    /// <summary>
    /// The id of the message that the attachment was written for.
    /// </summary>
    public readonly string MessageId;
    /// <summary>
    /// The name of the attachment.
    /// </summary>
    public readonly string Name;
    /// <summary>
    /// the attachment created.
    /// </summary>
    public readonly DateTime Created;
    /// <summary>
    /// The attachment expiry. The date after which it can be cleaned-up.
    /// </summary>
    public readonly DateTime Expiry;
    /// <summary>
    /// The attachment Metadata.
    /// </summary>
    public readonly IReadOnlyDictionary<string, string>? Metadata;

    /// <summary>
    /// Initializes a new instance of <see cref="AttachmentInfo"/>.
    /// </summary>
    public AttachmentInfo(string messageId, string name, DateTime created, DateTime expiry, IReadOnlyDictionary<string, string> metadata)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        MessageId = messageId;
        Name = name;
        Expiry = expiry;
        Metadata = metadata;
        Created = created;
    }

    /// <summary>
    /// Initializes a new instance of <see cref="AttachmentInfo"/>.
    /// </summary>
    public AttachmentInfo(string messageId, string name, DateTime created, DateTime expiry)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        MessageId = messageId;
        Name = name;
        Expiry = expiry;
        Created = created;
    }
}