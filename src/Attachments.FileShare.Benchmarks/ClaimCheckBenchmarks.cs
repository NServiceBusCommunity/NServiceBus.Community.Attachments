// Sends a byte[] payload and reads it back, through Attachments and through the
// file share claim check (NServiceBus.ClaimCheck).
// ClaimCheck does what the claim check pipeline does for a ClaimCheckProperty<byte[]>:
// serialize the value with SystemJsonClaimCheckSerializer and Put it on send, then Get it and deserialize it on receive.
[MemoryDiagnoser]
[GcServer(true)]
[SimpleJob(warmupCount: 2, iterationCount: 5)]
public class ClaimCheckBenchmarks
{
    static string directory = Path.Combine(Path.GetTempPath(), "AttachmentsClaimCheckBenchmark");
    static NServiceBus.SystemJsonClaimCheckSerializer serializer = new();
    Persister persister = null!;
    IClaimCheck claimCheck = null!;
    byte[] data = null!;
    string messageId = null!;

    [Params(1024, 1024 * 100, 1024 * 1024, 1024 * 1024 * 10)]
    public int DataSize { get; set; }

    [GlobalSetup]
    public void GlobalSetup()
    {
        var attachments = Path.Combine(directory, "attachments");
        Directory.CreateDirectory(attachments);
        persister = new(attachments);
        var claimChecks = Path.Combine(directory, "claimcheck");
        Directory.CreateDirectory(claimChecks);
        claimCheck = CreateClaimCheck(claimChecks);
    }

    // The claim check type is internal, so create it the way its feature does
    static IClaimCheck CreateClaimCheck(string basePath)
    {
        var type = typeof(NServiceBus.FileShareClaimCheck).Assembly
            .GetType("NServiceBus.FileShareClaimCheckImplementation", throwOnError: true)!;
        return (IClaimCheck) Activator.CreateInstance(type, basePath)!;
    }

    [IterationSetup]
    public void IterationSetup()
    {
        messageId = Guid.NewGuid().ToString();
        data = new byte[DataSize];
        Random.Shared.NextBytes(data);
    }

    [GlobalCleanup]
    public static void GlobalCleanup()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }
    }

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
}
