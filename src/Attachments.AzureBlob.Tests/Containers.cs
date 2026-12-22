using Azure;
using Azure.Storage.Blobs.Models;

// Each test gets its own container, so tests can run in parallel. Containers are emptied rather than
// deleted: Azure keeps a deleted container's name reserved for a while, so it can not be recreated
// straight away.
//
// Tests run against the storage account in the AzureStorageConnectionString environment variable,
// or against Azurite on its default ports when that is not set.
public static class Containers
{
    static string connectionString =
        Environment.GetEnvironmentVariable("AzureStorageConnectionString") ??
        "UseDevelopmentStorage=true";

    // Checked once per test run. When storage can not be reached every test fails straight away with
    // how to start Azurite, rather than each one retrying and then failing with a connection error.
    static Lazy<Task> reachable = new(EnsureReachable);

    public static async Task<BlobContainerClient> Build(string name)
    {
        var container = await Get(name);
        await container.CreateIfNotExistsAsync();
        await foreach (var blob in container.GetBlobsAsync(new GetBlobsOptions()))
        {
            await container.DeleteBlobIfExistsAsync(blob.Name, DeleteSnapshotsOption.IncludeSnapshots);
        }

        return container;
    }

    // A client for a container that may not exist yet.
    public static async Task<BlobContainerClient> Get(string name)
    {
        await reachable.Value;
        return new(connectionString, ContainerName(name));
    }

    static async Task EnsureReachable()
    {
        var options = new BlobClientOptions
        {
            Retry =
            {
                MaxRetries = 0,
                NetworkTimeout = TimeSpan.FromSeconds(10)
            }
        };
        var service = new BlobServiceClient(connectionString, options);
        try
        {
            await service.GetPropertiesAsync();
        }
        catch (RequestFailedException exception) when (exception.Status != 0)
        {
            // Storage answered, so it is reachable. Any problem with the response shows up in the tests.
        }
        catch (Exception exception) when (exception is RequestFailedException or HttpRequestException or OperationCanceledException)
        {
            throw new(
                $"""
                 Could not reach Azure Blob Storage at {service.Uri}.
                 The AzureBlob tests need Azurite listening on 127.0.0.1:10000, or the AzureStorageConnectionString
                 environment variable set to a storage account connection string. Start Azurite with one of:
                  * npm: npx --package azurite azurite-blob --skipApiVersionCheck --loose
                  * Docker: docker run --rm -p 10000:10000 mcr.microsoft.com/azure-storage/azurite azurite-blob --blobHost 0.0.0.0 --skipApiVersionCheck --loose
                  * Visual Studio's copy: "<Visual Studio folder>\Common7\IDE\Extensions\Microsoft\Azure Storage Emulator\azurite.exe" --skipApiVersionCheck --loose
                 --skipApiVersionCheck is needed because Azure.Storage.Blobs can use a newer storage API version than Azurite accepts.
                 """,
                exception);
        }
    }

    // Container names are 3 to 63 lower case letters, digits and single hyphens.
    static string ContainerName(string name)
    {
        var builder = new StringBuilder("test-");
        foreach (var ch in name)
        {
            if (char.IsAsciiLetterOrDigit(ch))
            {
                builder.Append(char.ToLowerInvariant(ch));
                continue;
            }

            if (builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        var containerName = builder.ToString().TrimEnd('-');
        if (containerName.Length > 63)
        {
            containerName = containerName[..63].TrimEnd('-');
        }

        return containerName;
    }
}
