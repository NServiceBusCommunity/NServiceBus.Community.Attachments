using Azure.Identity;

// ReSharper disable UnusedVariable

public class Usage
{
    string connectionString = null!;

    Usage(EndpointConfiguration configuration)
    {
        #region AzureBlobEnableAttachments

        var container = new BlobContainerClient(connectionString, "attachments");
        configuration.EnableAttachments(
            container,
            timeToKeep: _ => TimeSpan.FromDays(7));

        #endregion
    }

    void Recommended(EndpointConfiguration configuration)
    {
        #region AzureBlobEnableAttachmentsRecommended

        var container = new BlobContainerClient(connectionString, "attachments");
        configuration.EnableAttachments(
            container,
            timeToKeep: TimeToKeep.Default);

        #endregion
    }

    static void TokenCredential(EndpointConfiguration configuration)
    {
        #region AzureBlobTokenCredential

        var container = new BlobContainerClient(
            new Uri("https://myaccount.blob.core.windows.net/attachments"),
            new DefaultAzureCredential());
        configuration.EnableAttachments(container, TimeToKeep.Default);

        #endregion
    }

    void DisableCleanupTask(EndpointConfiguration configuration)
    {
        #region AzureBlobDisableCleanupTask

        var container = new BlobContainerClient(connectionString, "attachments");
        var attachments = configuration.EnableAttachments(
            container,
            timeToKeep: TimeToKeep.Default);
        attachments.DisableCleanupTask();

        #endregion
    }

    void DisableInstaller(EndpointConfiguration configuration)
    {
        #region AzureBlobDisableInstaller

        configuration.EnableInstallers();
        var container = new BlobContainerClient(connectionString, "attachments");
        var attachments = configuration.EnableAttachments(
            container,
            timeToKeep: TimeToKeep.Default);
        attachments.DisableInstaller();

        #endregion
    }

    static async Task Raw(BlobContainerClient container, Cancel cancel)
    {
        #region AzureBlobRaw

        var persister = new Persister(container);
        await persister.SaveString(
            messageId: "theMessageId",
            name: "theName",
            expiry: DateTime.UtcNow.AddDays(1),
            value: "the content",
            cancel: cancel);
        var attachment = await persister.GetString("theMessageId", "theName", cancel: cancel);

        #endregion
    }
}
