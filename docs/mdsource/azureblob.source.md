# Azure Blob Storage Attachments

Uses an [Azure Blob Storage](https://learn.microsoft.com/azure/storage/blobs/storage-blobs-introduction) container to store attachments for messages.


## Usage

Two settings are required as part of the default usage:

 * A [BlobContainerClient](https://learn.microsoft.com/dotnet/api/azure.storage.blobs.blobcontainerclient) for the container that stores attachments.
 * A default time to keep for attachments.

snippet: AzureBlobEnableAttachments


### Recommended Usage

Uses the `NServiceBus.Attachments.AzureBlob.TimeToKeep.Default` method for attachment cleanup.

This usage results in the following:

snippet: AzureBlobEnableAttachmentsRecommended


### Authentication

The `BlobContainerClient` can use any of the ways Azure Storage authenticates. For example, to use a managed identity in Azure, or the developer's own sign-in locally, use `DefaultAzureCredential` from [Azure.Identity](https://www.nuget.org/packages/Azure.Identity):

snippet: AzureBlobTokenCredential

The identity needs the [Storage Blob Data Contributor](https://learn.microsoft.com/azure/role-based-access-control/built-in-roles/storage#storage-blob-data-contributor) role on the container.


## The container

Use a container that holds only attachments. Purging, which happens at startup when the transport is configured to [purge on startup](https://docs.particular.net/nservicebus/messaging/purge-on-startup), deletes every attachment in the container. Blobs that were not written as attachments are ignored: they are not read, cleaned up or purged.


### Installer

When [installers](https://docs.particular.net/nservicebus/operations/installers) are enabled the container is created if it does not exist. Creating a container needs permissions on the storage account, not only on the container. When the endpoint has only container permissions, for example when it uses a SAS scoped to the container, create the container up front and disable the installer:

snippet: AzureBlobDisableInstaller


## How attachments are stored

Each attachment is a single block blob named `{messageId}/{name}`. The message id and the name are lower cased, so reads are case insensitive like the other storage types, and URL escaped, so any character can be used in either.

The blob's own [metadata](https://learn.microsoft.com/rest/api/storageservices/setting-and-retrieving-properties-and-metadata-for-blob-resources) holds the original message id and name, when the attachment was created, when it expires, and the attachment's metadata as JSON. Data and metadata are written in one request, so an attachment is never seen without its expiry.

 * **Metadata size:** Azure allows 8 KB of metadata per blob. The attachment's metadata, URL escaped, has to fit in that along with the message id, name and dates. Saving an attachment whose metadata does not fit throws an `ArgumentException`.
 * **No overwrites:** Writes are conditioned on the blob not existing. Saving a second attachment with the same name for a message throws, the same as the other storage types.
 * **Duplicates are copied in Azure:** `DuplicateIncoming` uses a server side copy, so the data does not pass through the endpoint.
 * **Immediate writes:** `OpenOutgoingAttachment` creates an empty blob, with the attachment's metadata, when it is opened. The data is committed when the stream is disposed.


## Cleanup

The cleanup task runs hourly. It lists the attachments in the container and deletes those that have expired. For containers that hold very many attachments, an alternative is to disable the cleanup task and add an Azure Storage [lifecycle management](https://learn.microsoft.com/azure/storage/blobs/lifecycle-management-overview) rule that deletes blobs some time after they were created.


## Raw usage

The `NServiceBus.Community.Attachments.AzureBlob.Raw` package contains the `Persister` without the NServiceBus dependency. Use it to read and write attachments from outside an endpoint:

snippet: AzureBlobRaw


include: attachments
