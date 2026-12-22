namespace NServiceBus.Attachments.FileShare
#if Raw
    .Raw
#endif
    ;

public partial class Persister
{
    /// <inheritdoc />
    public virtual async Task CopyTo(string messageId, string name, Stream target, Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        var attachmentDirectory = GetAttachmentDirectory(messageId, name);
        var dataFile = GetDataFile(attachmentDirectory);
        await using var fileStream = OpenData(dataFile, messageId, name);
        await fileStream.CopyToAsync(target, FileHelpers.CopyBufferSize, cancel);
    }
}