public class PipeHelperTests
{
    [Test]
    public async Task WriterException_PropagatedToReader()
    {
        var (_, readerStream) = PipeHelper.StartWriter(
            _ => throw new InvalidOperationException("writer failed"));

        await using (readerStream)
        {
            var readException = await Assert.ThrowsAsync<InvalidOperationException>(
                () => readerStream.CopyToAsync(Stream.Null));
            await Assert.That(readException!.Message).IsEqualTo("writer failed");
        }
    }

    [Test]
    public async Task ReadFromWriter_ReturnsReaderResult()
    {
        var result = await PipeHelper.ReadFromWriter(
            stream => stream.WriteAsync(new byte[10]).AsTask(),
            async stream =>
            {
                using var memory = new MemoryStream();
                await stream.CopyToAsync(memory);
                return memory.Length;
            });

        await Assert.That(result).IsEqualTo(10L);
    }

    [Test]
    public async Task ReadFromWriter_WriterException_ReachesCallerOnceWriterHasFinished()
    {
        var writerFinished = false;
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => PipeHelper.ReadFromWriter(
                async stream =>
                {
                    try
                    {
                        await stream.WriteAsync(new byte[10]);
                        throw new InvalidOperationException("writer failed");
                    }
                    finally
                    {
                        writerFinished = true;
                    }
                },
                stream => stream.CopyToAsync(Stream.Null)));

        await Assert.That(exception!.Message).IsEqualTo("writer failed");
        await Assert.That(writerFinished).IsTrue();
    }

    // The reader fails on its own while the writer is still running. The read's exception is
    // reported straight away, without waiting for the writer, and when the writer later fails as
    // well its exception is observed rather than left to the finalizer.
    [Test]
    public async Task ReadFromWriter_ReaderException_ReportedWithoutWaitingAndWriterObserved()
    {
        const string writerMessage = "writer failed after the read did";
        var unobserved = new List<Exception>();
        void OnUnobserved(object? sender, UnobservedTaskExceptionEventArgs args)
        {
            if (args.Exception.ToString().Contains(writerMessage))
            {
                lock (unobserved)
                {
                    unobserved.Add(args.Exception);
                }
            }
        }

        var gate = new TaskCompletionSource();
        var writerDone = new TaskCompletionSource();
        TaskScheduler.UnobservedTaskException += OnUnobserved;
        try
        {
            var read = PipeHelper.ReadFromWriter(
                async stream =>
                {
                    try
                    {
                        await stream.WriteAsync(new byte[1024]);
                        await gate.Task;
                        throw new InvalidOperationException(writerMessage);
                    }
                    finally
                    {
                        writerDone.SetResult();
                    }
                },
                async stream =>
                {
                    await stream.ReadExactlyAsync(new byte[1024]);
                    throw new InvalidOperationException("reader failed");
                });

            // The gate only opens after ReadFromWriter has thrown, so waiting for the writer would time out.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => read.WaitAsync(TimeSpan.FromSeconds(10)));
            await Assert.That(exception!.Message).IsEqualTo("reader failed");

            gate.SetResult();
            await writerDone.Task.WaitAsync(TimeSpan.FromSeconds(10));
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= OnUnobserved;
        }

        await Assert.That(unobserved).IsEmpty();
    }
}
