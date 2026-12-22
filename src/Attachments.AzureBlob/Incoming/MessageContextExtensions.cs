using NServiceBus.Attachments.AzureBlob;

namespace NServiceBus;

/// <summary>
/// Contextual extensions to manipulate attachments.
/// </summary>
public static partial class AzureBlobAttachmentsMessageContextExtensions
{
    /// <summary>
    /// Provides an instance of <see cref="IMessageAttachments" /> for reading attachments.
    /// </summary>
    public static IMessageAttachments Attachments(this HandlerContext context)
    {
        var contextBag = context.Extensions;
        // check the context for a IMessageAttachments in case a mocked instance is injected for testing
        if (contextBag.TryGet<IMessageAttachments>(out var attachments))
        {
            return attachments;
        }

        if (contextBag.TryGet<AzureBlobAttachmentState>(out var state))
        {
            return new MessageAttachments(context.MessageId, state.Persister);
        }

        throw new($"Attachments used when not enabled. For example IMessageHandlerContext.{nameof(Attachments)}() was used but Attachments was not enabled via EndpointConfiguration.{nameof(AzureBlobAttachmentsExtensions.EnableAttachments)}().");
    }
}