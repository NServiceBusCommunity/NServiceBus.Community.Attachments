using System.Reflection;

// Sends a byte[] payload and reads it back, through Attachments and through the
// Azure Blob Storage claim check (NServiceBus.DataBus.AzureBlobStorage).
// ClaimCheck does what the claim check pipeline does for a ClaimCheckProperty<byte[]>:
// serialize the value with SystemJsonClaimCheckSerializer and Put it on send, then Get it and deserialize it on receive.
[MemoryDiagnoser]
[GcServer(true)]
// Azurite timings vary a lot from one process to the next, so each case runs in three processes and the results are averaged
[SimpleJob(launchCount: 3, warmupCount: 2, iterationCount: 5)]
public class ClaimCheckBenchmarks
{
    const string containerName = "claimcheck-benchmark";
    static NServiceBus.SystemJsonClaimCheckSerializer serializer = new();
    BlobContainerClient container = null!;
    Persister persister = null!;
    IClaimCheck claimCheck = null!;
    byte[] data = null!;
    string messageId = null!;

    [Params(1024, 1024 * 100, 1024 * 1024, 1024 * 1024 * 10)]
    public int DataSize { get; set; }

    [GlobalSetup]
    public void GlobalSetup()
    {
        container = Storage.Container(containerName);
        persister = new(container);
        claimCheck = CreateClaimCheck();
        claimCheck.Start().GetAwaiter().GetResult();
    }

    // The claim check type is internal, so create it the way its feature does, with the default settings
    static IClaimCheck CreateClaimCheck()
    {
        var assembly = typeof(NServiceBus.AzureClaimCheck).Assembly;
        var settingsType = assembly.GetType("NServiceBus.ClaimCheck.AzureBlobStorage.ClaimCheckSettings", throwOnError: true)!;
        var settings = Activator.CreateInstance(settingsType)!;
        settingsType
            .GetField("Container", BindingFlags.Public | BindingFlags.Instance)!
            .SetValue(settings, containerName);
        var claimCheckType = assembly.GetType("NServiceBus.ClaimCheck.AzureBlobStorage.BlobStorageClaimCheck", throwOnError: true)!;
        return (IClaimCheck) Activator.CreateInstance(claimCheckType, new ServiceClientProvider(Storage.ServiceClient()), settings)!;
    }

    [IterationSetup]
    public void IterationSetup()
    {
        messageId = Guid.NewGuid().ToString();
        data = new byte[DataSize];
        Random.Shared.NextBytes(data);
    }

    [GlobalCleanup]
    public void GlobalCleanup() =>
        Storage.Empty(container);

    [Benchmark(Baseline = true)]
    public async Task<byte[]> ClaimCheck()
    {
        string key;
        using (var stream = new MemoryStream())
        {
            serializer.Serialize(data, stream);
            stream.Position = 0;
            key = await claimCheck.Put(stream, TimeSpan.MaxValue);
        }

        await using var result = await claimCheck.Get(key);
        return (byte[]) serializer.Deserialize(typeof(byte[]), result);
    }

    [Benchmark]
    public async Task<byte[]> AttachmentsBytes()
    {
        await persister.SaveStream(
            messageId, "attachment", DateTime.UtcNow.AddDays(1), new MemoryStream(data));
        var result = await persister.GetBytes(messageId, "attachment");
        return result.Bytes;
    }

    [Benchmark]
    public async Task AttachmentsStream()
    {
        await persister.SaveStream(
            messageId, "attachment", DateTime.UtcNow.AddDays(1), new MemoryStream(data));
        await using var result = await persister.GetStream(messageId, "attachment");
        await result.CopyToAsync(Stream.Null);
    }

    sealed class ServiceClientProvider(BlobServiceClient client) :
        IProvideBlobServiceClient
    {
        public BlobServiceClient Client => client;
    }
}
