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
/// Extensions for <see cref="IMessageAttachments"/>.
/// </summary>
public static class IncomingAttachmentExtensions
{
    /// <summary>
    /// Copies all attachments for the current message to <paramref name="directory"/>.
    /// </summary>
    public static Task CopyToDirectory(
        this IMessageAttachments attachments,
        string directory,
        string? nameForDefault = default,
        Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(directory);
        Guard.AgainstEmpty(nameForDefault);
        Directory.CreateDirectory(directory);

        return attachments.ProcessStreams(
            async (stream, cancel) =>
            {
                var name = stream.Name;
                if (name == "default" && nameForDefault is not null)
                {
                    name = nameForDefault;
                }

                name = name.TrimStart('\\', '/');
                var file = Path.Combine(directory, name);
                var fileDirectory = Path.GetDirectoryName(file)!;
                Directory.CreateDirectory(fileDirectory);
                File.Delete(file);
                await using var fileStream = File.Create(file);
                await stream.CopyToAsync(fileStream, 4096, cancel);
            },
            cancel);
    }

    /// <summary>
    /// Read the attachment named <paramref name="name"/>, for the current message, as JSON with
    /// <see cref="JsonSerializer"/>. The JSON is deserialized straight from storage, so it is never held in memory in full.
    /// Write it with <c>AddJson</c>.
    /// </summary>
    public static Task<T?> GetJson<T>(
        this IMessageAttachments attachments,
        string name,
        JsonSerializerOptions? options = null,
        Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(name);
        return ReadJson<T>(
            _ => attachments.ProcessStream(name, _, cancel),
            (stream, cancel) => JsonSerializer.DeserializeAsync<T>(stream, options, cancel));
    }

    /// <summary>
    /// Read the attachment named <paramref name="name"/>, for the current message, as JSON with
    /// <paramref name="typeInfo"/>, for example from a source generated <see cref="System.Text.Json.Serialization.JsonSerializerContext"/>.
    /// The JSON is deserialized straight from storage, so it is never held in memory in full.
    /// Write it with <c>AddJson</c>.
    /// </summary>
    public static Task<T?> GetJson<T>(
        this IMessageAttachments attachments,
        string name,
        JsonTypeInfo<T> typeInfo,
        Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(name);
        return ReadJson<T>(
            _ => attachments.ProcessStream(name, _, cancel),
            (stream, cancel) => JsonSerializer.DeserializeAsync(stream, typeInfo, cancel));
    }

    /// <summary>
    /// Read the attachment named <paramref name="name"/>, for the message with <paramref name="messageId"/>, as JSON
    /// with <see cref="JsonSerializer"/>. The JSON is deserialized straight from storage, so it is never held in memory in full.
    /// </summary>
    public static Task<T?> GetJsonForMessage<T>(
        this IMessageAttachments attachments,
        string messageId,
        string name,
        JsonSerializerOptions? options = null,
        Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        return ReadJson<T>(
            _ => attachments.ProcessStreamForMessage(messageId, name, _, cancel),
            (stream, cancel) => JsonSerializer.DeserializeAsync<T>(stream, options, cancel));
    }

    /// <summary>
    /// Read the attachment named <paramref name="name"/>, for the message with <paramref name="messageId"/>, as JSON
    /// with <paramref name="typeInfo"/>. The JSON is deserialized straight from storage, so it is never held in memory in full.
    /// </summary>
    public static Task<T?> GetJsonForMessage<T>(
        this IMessageAttachments attachments,
        string messageId,
        string name,
        JsonTypeInfo<T> typeInfo,
        Cancel cancel = default)
    {
        Guard.AgainstNullOrEmpty(messageId);
        Guard.AgainstNullOrEmpty(name);
        return ReadJson<T>(
            _ => attachments.ProcessStreamForMessage(messageId, name, _, cancel),
            (stream, cancel) => JsonSerializer.DeserializeAsync(stream, typeInfo, cancel));
    }

    static async Task<T?> ReadJson<T>(
        Func<Func<AttachmentStream, Cancel, Task>, Task> process,
        Func<Stream, Cancel, ValueTask<T?>> deserialize)
    {
        T? result = default;
        await process(async (stream, cancel) => result = await deserialize(stream, cancel));
        return result;
    }
}