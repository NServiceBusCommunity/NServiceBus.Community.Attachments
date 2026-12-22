// Uses Azurite unless AzureStorageConnectionString points at a real account, the same as the tests
static class Storage
{
    static string connectionString =
        Environment.GetEnvironmentVariable("AzureStorageConnectionString") ??
        "UseDevelopmentStorage=true";

    public static BlobServiceClient ServiceClient() =>
        new(connectionString);

    public static BlobContainerClient Container(string name)
    {
        var container = ServiceClient().GetBlobContainerClient(name);
        container.CreateIfNotExists();
        return container;
    }

    // Each benchmark case runs in its own process, so empty the container rather than delete it,
    // since a deleted container can't be created again straight away
    public static void Empty(BlobContainerClient container)
    {
        foreach (var blob in container.GetBlobs())
        {
            container.DeleteBlobIfExists(blob.Name);
        }
    }
}
