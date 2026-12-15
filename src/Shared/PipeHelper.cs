using System.IO.Pipelines;

static class PipeHelper
{
    /// <summary>
    /// Starts the writer on a background thread and returns the reader stream.
    /// Task.Run ensures the writer runs on a separate thread so the
    /// reader can start immediately, even if the writer does synchronous
    /// work before its first await.
    /// </summary>
    public static (Task writerTask, Stream readerStream) StartWriter(Func<Stream, Task> writer, Cancel cancel = default)
    {
        var pipe = new Pipe();
        var writerTask = Task.Run(() => WriteToPipe(writer, pipe), cancel);
        return (writerTask, pipe.Reader.AsStream());
    }

    /// <summary>
    /// Streams the writer's output into the reader. When the reader fails, its exception is thrown
    /// straight away and the writer's task is observed rather than awaited, so whatever the writer
    /// throws does not surface a second time, later, as an unobserved task exception.
    /// </summary>
    public static async Task<T> ReadFromWriter<T>(Func<Stream, Task> writer, Func<Stream, Task<T>> reader, Cancel cancel = default)
    {
        var (writerTask, readerStream) = StartWriter(writer, cancel);
        T result;
        try
        {
            await using (readerStream)
            {
                result = await reader(readerStream);
            }
        }
        catch
        {
            // Whatever the writer throws either caused the read failure or was caused by it, so
            // the read's exception is the one reported.
            Observe(writerTask);
            throw;
        }

        await writerTask;
        return result;
    }

    public static Task ReadFromWriter(Func<Stream, Task> writer, Func<Stream, Task> reader, Cancel cancel = default) =>
        ReadFromWriter(
            writer,
            async stream =>
            {
                await reader(stream);
                return true;
            },
            cancel);

    static void Observe(Task task) =>
        _ = task.ContinueWith(
            static faulted => _ = faulted.Exception,
            Cancel.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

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
