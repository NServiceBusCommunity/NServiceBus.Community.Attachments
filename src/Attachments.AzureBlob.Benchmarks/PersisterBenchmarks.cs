[MemoryDiagnoser]
[GcServer(true)]
// Azurite timings vary a lot from one process to the next, so each case runs in three processes and the results are averaged
[SimpleJob(launchCount: 3, warmupCount: 2, iterationCount: 5)]
public class PersisterBenchmarks
{
    BlobContainerClient container = null!;
    Persister persister = null!;
    byte[] data = null!;
    string stringData = null!;
    string messageId = null!;

    [Params(1024, 1024 * 100, 1024 * 1024, 1024 * 1024 * 10)]
    public int DataSize { get; set; }

    [GlobalSetup]
    public async Task GlobalSetup()
    {
        container = await Storage.Container("attachments-benchmark");
        persister = new(container);
    }

    [IterationSetup]
    public void IterationSetup()
    {
        // Attachments are never overwritten, so each iteration saves under a new message id
        messageId = Guid.NewGuid().ToString();
        data = new byte[DataSize];
        Random.Shared.NextBytes(data);
        stringData = new('x', DataSize);
    }

    [GlobalCleanup]
    public Task GlobalCleanup() =>
        Storage.Empty(container);

    [Benchmark]
    public async Task SaveStream()
    {
        var dataSize = DataSize;
        var pipe = new Pipe();
        var writerTask = Task.Run(async () =>
        {
            try
            {
                const int chunkSize = 8192;
                var remaining = dataSize;
                while (remaining > 0)
                {
                    var size = Math.Min(chunkSize, remaining);
                    var buffer = pipe.Writer.GetMemory(size);
                    Random.Shared.NextBytes(buffer.Span[..size]);
                    pipe.Writer.Advance(size);
                    await pipe.Writer.FlushAsync();
                    remaining -= size;
                }
            }
            finally
            {
                await pipe.Writer.CompleteAsync();
            }
        });
        var readerStream = pipe.Reader.AsStream();
        await using (readerStream)
        {
            await persister.SaveStream(
                messageId, "attachment", DateTime.UtcNow.AddDays(1), readerStream);
            await writerTask;
        }
    }

    [Benchmark]
    public Task SaveBytes() =>
        persister.SaveStream(
            messageId, "attachment", DateTime.UtcNow.AddDays(1), new MemoryStream(data));

    [Benchmark]
    public async Task SaveAndGetBytes()
    {
        await persister.SaveStream(
            messageId, "attachment", DateTime.UtcNow.AddDays(1), new MemoryStream(data));
        await persister.GetBytes(messageId, "attachment");
    }

    [Benchmark]
    public Task SaveString() =>
        persister.SaveString(
            messageId, "attachment", DateTime.UtcNow.AddDays(1), stringData);

    [Benchmark]
    public async Task SaveAndGetString()
    {
        await persister.SaveString(
            messageId, "attachment", DateTime.UtcNow.AddDays(1), stringData);
        await persister.GetString(messageId, "attachment");
    }

    [Benchmark]
    public async Task SaveAndCopyTo()
    {
        var stream = new MemoryStream(data);
        await persister.SaveStream(
            messageId, "attachment", DateTime.UtcNow.AddDays(1), stream);
        await persister.CopyTo(messageId, "attachment", Stream.Null);
    }

    [Benchmark]
    public async Task SaveAndGetStream()
    {
        var stream = new MemoryStream(data);
        await persister.SaveStream(
            messageId, "attachment", DateTime.UtcNow.AddDays(1), stream);
        await using var result = await persister.GetStream(messageId, "attachment");
    }
}
