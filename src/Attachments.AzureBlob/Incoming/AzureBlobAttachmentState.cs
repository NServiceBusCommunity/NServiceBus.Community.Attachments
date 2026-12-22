using NServiceBus.Attachments.AzureBlob;

class AzureBlobAttachmentState
{
    public readonly IPersister Persister;

    public AzureBlobAttachmentState(IPersister persister) =>
        Persister = persister;
}