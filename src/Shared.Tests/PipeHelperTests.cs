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
            "name",
            _ => _.WriteAsync(new byte[10]).AsTask(),
            async _ =>
            {
                using var memory = new MemoryStream();
                await _.CopyToAsync(memory);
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
                "name",
                async _ =>
                {
                    try
                    {
                        await _.WriteAsync(new byte[10]);
                        throw new InvalidOperationException("writer failed");
                    }
                    finally
                    {
                        writerFinished = true;
                    }
                },
                _ => _.CopyToAsync(Stream.Null)));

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
        void OnUnobserved(object? sender, UnobservedTaskExceptionEventArgs arguments)
        {
            if (arguments.Exception.ToString().Contains(writerMessage))
            {
                lock (unobserved)
                {
                    unobserved.Add(arguments.Exception);
                }
            }
        }

        var gate = new TaskCompletionSource();
        TaskScheduler.UnobservedTaskException += OnUnobserved;
        try
        {
            var read = PipeHelper.ReadFromWriter(
                "name",
                async _ =>
                {
                    await _.WriteAsync(new byte[1024]);
                    await gate.Task;
                    throw new InvalidOperationException(writerMessage);
                },
                async _ =>
                {
                    await _.ReadExactlyAsync(new byte[1024]);
                    throw new InvalidOperationException("reader failed");
                });

            // The gate only opens after ReadFromWriter has thrown, so waiting for the writer would time out.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => read.WaitAsync(TimeSpan.FromSeconds(10)));
            await Assert.That(exception!.Message).IsEqualTo("reader failed");

            // Opened from a pool thread, which has no synchronization context, the gate resumes the
            // writer inline: by the time SetResult returns the writer has thrown and its task has
            // faulted, so the collection below can find that task.
            await Task.Run(gate.SetResult);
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

    // Once the read has failed nothing drains the pipe, so the writer is stopped at its next write
    // rather than copying the rest of its source into the void.
    [Test]
    public async Task ReadFromWriter_ReaderException_StopsWriter()
    {
        var writerStopped = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var buffer = new byte[1024];
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => PipeHelper.ReadFromWriter(
                "name",
                async _ =>
                {
                    try
                    {
                        // About 100 MB: far more than the pipe buffers, so only a failed write ends it early.
                        for (var i = 0; i < 100_000; i++)
                        {
                            await _.WriteAsync(buffer);
                        }
                    }
                    catch (Exception writeException)
                    {
                        writerStopped.SetResult(writeException);
                        throw;
                    }

                    writerStopped.SetResult(null);
                },
                async _ =>
                {
                    await _.ReadExactlyAsync(new byte[1024]);
                    throw new InvalidOperationException("reader failed");
                }));
        await Assert.That(exception!.Message).IsEqualTo("reader failed");

        var writerException = await writerStopped.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await Assert.That(writerException is OperationCanceledException).IsTrue();
    }

    [Test]
    public async Task IsSeparateFailure_SameExceptionAsRead()
    {
        var writerException = new InvalidOperationException("writer failed");

        await Assert.That(PipeHelper.IsSeparateFailure(writerException, writerException)).IsFalse();
    }

    [Test]
    public async Task IsSeparateFailure_ReadWrapsWriterException()
    {
        var writerException = new InvalidOperationException("writer failed");
        var readException = new Exception("save failed", writerException);

        await Assert.That(PipeHelper.IsSeparateFailure(writerException, readException)).IsFalse();
    }

    [Test]
    public async Task IsSeparateFailure_WriterStoppedByCancellation()
    {
        var writerException = new Exception("writer failed", new OperationCanceledException());
        var readException = new InvalidOperationException("save failed");

        await Assert.That(PipeHelper.IsSeparateFailure(writerException, readException)).IsFalse();
    }

    [Test]
    public async Task IsSeparateFailure_UnrelatedWriterException()
    {
        var writerException = new InvalidOperationException("writer failed");
        var readException = new TimeoutException("save timed out");

        await Assert.That(PipeHelper.IsSeparateFailure(writerException, readException)).IsTrue();
    }
}
