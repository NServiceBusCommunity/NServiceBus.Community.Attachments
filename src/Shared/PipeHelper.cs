using System.IO.Pipelines;
#if !Raw
using NServiceBus.Logging;
#endif

static class PipeHelper
{
#if !Raw
    static ILog log = LogManager.GetLogger(typeof(PipeHelper));
#endif

    /// <summary>
    /// Starts the writer on a background thread and returns the reader stream.
    /// Task.Run ensures the writer runs on a separate thread so the
    /// reader can start immediately, even if the writer does synchronous
    /// work before its first await.
    /// </summary>
    public static (Task writerTask, Stream readerStream) StartWriter(Func<Stream, Task> writer)
    {
        var pipe = new Pipe();
        return (RunWriter(writer, pipe), pipe.Reader.AsStream());
    }

    /// <summary>
    /// Streams the writer's output into the reader. When the reader fails, its exception is thrown
    /// straight away and the writer is stopped at its next write and observed rather than awaited,
    /// so whatever the writer throws does not surface a second time, later, as an unobserved task
    /// exception.
    /// </summary>
    public static async Task<T> ReadFromWriter<T>(string name, Func<Stream, Task> writer, Func<Stream, Task<T>> reader)
    {
        var pipe = new Pipe();
        var writerTask = RunWriter(writer, pipe);
        var readerStream = pipe.Reader.AsStream();
        T result;
        try
        {
            result = await reader(readerStream);
        }
        catch (Exception exception)
        {
            // Nothing reads the pipe any more, so the writer's next write fails instead of copying
            // the rest of its source into the void while the caller cleans up what it reads from.
            // Cancel before completing the reader: once the reader is complete, flushes succeed and
            // discard the data, so a writer that got there first would run to the end of its source.
            pipe.Writer.CancelPendingFlush();
            await readerStream.DisposeAsync();
            Observe(writerTask, name, exception);
            throw;
        }

        await readerStream.DisposeAsync();
        await writerTask;
        return result;
    }

    public static Task ReadFromWriter(string name, Func<Stream, Task> writer, Func<Stream, Task> reader) =>
        ReadFromWriter(
            name,
            writer,
            async _ =>
            {
                await reader(_);
                return true;
            });

    /// <summary>
    /// The writer has no cancellation token of its own, so none is passed to Task.Run either: a token
    /// that fired before the writer started would skip WriteToPipe, and the pipe would never complete.
    /// </summary>
    static Task RunWriter(Func<Stream, Task> writer, Pipe pipe) =>
        Task.Run(() => WriteToPipe(writer, pipe));

    // Reading the faulted task's Exception marks it observed.
    static void Observe(Task writerTask, string name, Exception readException) =>
        _ = writerTask.ContinueWith(
            _ => LogIfSeparateFailure(name, _.Exception!.InnerException!, readException),
            Cancel.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

    // ReSharper disable UnusedParameter.Local
    static void LogIfSeparateFailure(string name, Exception writerException, Exception readException)
        // ReSharper restore UnusedParameter.Local
    {
#if !Raw
        if (IsSeparateFailure(writerException, readException))
        {
            log.Warn($"Saving attachment '{name}' failed, and its stream writer then failed as well. The save's exception was thrown to the sender; this is the writer's.", writerException);
        }
#endif
    }

    /// <summary>
    /// The caller already has the read's exception. The writer's is a separate failure unless it is
    /// that same exception (a failed writer fails the read with its own exception) or the
    /// cancellation that stopped the writer once the read had failed.
    /// </summary>
    internal static bool IsSeparateFailure(Exception writerException, Exception readException) =>
        !Chain(writerException).Any(_ => _ is OperationCanceledException) &&
        !Chain(readException).Any(_ => ReferenceEquals(_, writerException));

    static IEnumerable<Exception> Chain(Exception exception)
    {
        var pending = new Stack<Exception>();
        pending.Push(exception);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            yield return current;
            if (current is AggregateException aggregate)
            {
                // pushed in reverse so they are visited in their original order
                for (var i = aggregate.InnerExceptions.Count - 1; i >= 0; i--)
                {
                    pending.Push(aggregate.InnerExceptions[i]);
                }

                continue;
            }

            if (current.InnerException is { } innerException)
            {
                pending.Push(innerException);
            }
        }
    }

    static async Task WriteToPipe(Func<Stream, Task> writer, Pipe pipe)
    {
        Exception? error = null;
        try
        {
            await writer(new PositionTrackingStream(pipe.Writer.AsStream()));
        }
        catch (Exception ex)
        {
            error = ex;
            throw;
        }
        finally
        {
            await pipe.Writer.CompleteAsync(error);
        }
    }
}
