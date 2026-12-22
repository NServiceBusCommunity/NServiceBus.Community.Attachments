using Azure;

namespace NServiceBus.Attachments.AzureBlob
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
        try
        {
            await GetBlob(messageId, name).DownloadToAsync(target, cancel);
        }
        catch (RequestFailedException exception) when (IsNotFound(exception))
        {
            throw NotFound(messageId, name, exception);
        }
    }
}
