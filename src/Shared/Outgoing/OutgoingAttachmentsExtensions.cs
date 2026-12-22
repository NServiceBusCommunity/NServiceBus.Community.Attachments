using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace NServiceBus.Attachments
#if FileShare
.FileShare
#endif
#if Sql
.Sql
#endif
#if AzureBlob
.AzureBlob
#endif
#if Raw
.Raw
#endif
;

/// <summary>
/// Extensions for <see cref="IOutgoingAttachments"/>.
/// </summary>
public static class OutgoingAttachmentsExtensions
{
    /// <summary>
    /// Add a file to the <paramref name="attachments"/>.
    /// </summary>
    public static void AddFile(
        this IOutgoingAttachments attachments,
        string file,
        string? name = default)
    {
        Guard.FileExists(file);
        Guard.AgainstEmpty(name);

        attachments.AddStream(
            name ?? "default",
            async stream =>
            {
                await using var fileStream = File.OpenRead(file);
                await fileStream.CopyToAsync(stream);
            });
    }

    /// <summary>
    /// Add an attachment named <paramref name="name"/> that holds <paramref name="value"/> serialized as JSON with
    /// <see cref="JsonSerializer"/>. The value is serialized straight to storage when the message is sent, so the
    /// JSON is never held in memory in full. Read it with <c>GetJson</c>.
    /// </summary>
    public static void AddJson<T>(
        this IOutgoingAttachments attachments,
        string name,
        T value,
        JsonSerializerOptions? options = null,
        GetTimeToKeep? timeToKeep = null,
        Action? cleanup = null,
        IReadOnlyDictionary<string, string>? metadata = null)
    {
        Guard.AgainstNullOrEmpty(name);
        attachments.AddStream(
            name,
            _ => JsonSerializer.SerializeAsync(_, value, options),
            timeToKeep,
            cleanup,
            metadata);
    }

    /// <summary>
    /// Add an attachment named <paramref name="name"/> that holds <paramref name="value"/> serialized as JSON with
    /// <paramref name="typeInfo"/>, for example from a source generated <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>.
    /// The value is serialized straight to storage when the message is sent, so the JSON is never held in memory in full.
    /// Read it with <c>GetJson</c>.
    /// </summary>
    public static void AddJson<T>(
        this IOutgoingAttachments attachments,
        string name,
        T value,
        JsonTypeInfo<T> typeInfo,
        GetTimeToKeep? timeToKeep = null,
        Action? cleanup = null,
        IReadOnlyDictionary<string, string>? metadata = null)
    {
        Guard.AgainstNullOrEmpty(name);
        attachments.AddStream(
            name,
            _ => JsonSerializer.SerializeAsync(_, value, typeInfo),
            timeToKeep,
            cleanup,
            metadata);
    }

    /// <summary>
    /// Add an outgoing attachment whose data is produced by transforming the incoming attachment of the same name
    /// for the current message. See <see cref="IOutgoingAttachments.AddFromIncoming"/>.
    /// </summary>
    public static void AddFromIncoming(
        this IOutgoingAttachments attachments,
        string name,
        Func<Stream, Stream, Cancel, Task> transform,
        bool bufferSource = false,
        bool bufferSink = false,
        GetTimeToKeep? timeToKeep = null,
        Action? cleanup = null,
        IReadOnlyDictionary<string, string>? metadata = null) =>
        attachments.AddFromIncoming(name, name, transform, bufferSource, bufferSink, timeToKeep, cleanup, metadata);

    /// <summary>
    /// Add an outgoing attachment whose data is produced by transforming the default-named incoming attachment
    /// of the current message. The produced attachment is registered with the default name.
    /// See <see cref="IOutgoingAttachments.AddFromIncoming"/>.
    /// </summary>
    public static void AddFromIncoming(
        this IOutgoingAttachments attachments,
        Func<Stream, Stream, Cancel, Task> transform,
        bool bufferSource = false,
        bool bufferSink = false,
        GetTimeToKeep? timeToKeep = null,
        Action? cleanup = null,
        IReadOnlyDictionary<string, string>? metadata = null) =>
        attachments.AddFromIncoming("default", "default", transform, bufferSource, bufferSink, timeToKeep, cleanup, metadata);
}
