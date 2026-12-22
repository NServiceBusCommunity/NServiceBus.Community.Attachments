using System.Globalization;

namespace NServiceBus.Attachments.FileShare
#if Raw
    .Raw
#endif
    ;

/// <summary>
/// Raw access to manipulating attachments outside of the context of the NServiceBus pipeline.
/// </summary>
public partial class Persister :
    IPersister
{
    string fileShare;

    /// <summary>
    /// Instantiate a new instance of <see cref="Persister" />.
    /// </summary>
    public Persister(string fileShare)
    {
        Guard.AgainstNullOrEmpty(fileShare);
        this.fileShare = fileShare;
    }

    string GetAttachmentDirectory(string messageId, string name)
    {
        var messageDirectory = GetMessageDirectory(messageId);
        return Path.Combine(messageDirectory, name);
    }

    string GetMessageDirectory(string messageId) =>
        Path.Combine(fileShare, messageId);

    DateTime ParseExpiry(string value) =>
        DateTime.ParseExact(value, dateTimeFormat, null, DateTimeStyles.AdjustToUniversal);

    string dateTimeFormat = "yyyy-MM-ddTHHmm";

    static string GetDataFile(string attachmentDirectory) =>
        Path.Combine(attachmentDirectory, "data");

    static void ThrowIfDirectoryNotFound(string path, string messageId)
    {
        if (Directory.Exists(path))
        {
            return;
        }

        throw new($"Could not find attachment. MessageId:{messageId}, Path:{path}");
    }

    static void ThrowIfFileNotFound(string path, string messageId, string name)
    {
        if (File.Exists(path))
        {
            return;
        }

        throw NotFound(path, messageId, name);
    }

    static Exception NotFound(string path, string messageId, string name) =>
        new($"Could not find attachment. MessageId:{messageId}, Name:{name}, Path:{path}");

    static bool IsNotFound(Exception exception) =>
        exception is FileNotFoundException or DirectoryNotFoundException;

    // Opening the file is what detects a missing attachment, which saves a separate existence check
    static FileStream OpenData(string dataFile, string messageId, string name)
    {
        try
        {
            return FileHelpers.OpenRead(dataFile);
        }
        catch (Exception exception) when (IsNotFound(exception))
        {
            throw NotFound(dataFile, messageId, name);
        }
    }

    static async Task<byte[]> ReadData(string dataFile, string messageId, string name, Cancel cancel)
    {
        try
        {
            return await FileHelpers.ReadBytes(cancel, dataFile);
        }
        catch (Exception exception) when (IsNotFound(exception))
        {
            throw NotFound(dataFile, messageId, name);
        }
    }

    // Creating the data file is what detects an existing attachment. That saves a separate
    // existence check, and of two concurrent saves of the same attachment only one can succeed
    static FileStream CreateData(string attachmentDirectory, string dataFile, string messageId, string name, int bufferSize)
    {
        try
        {
            return FileHelpers.OpenWrite(dataFile, bufferSize);
        }
        catch (IOException) when (File.Exists(dataFile))
        {
            throw new Exception($"Attachment already exists. MessageId:{messageId}, Name:{name}, Path:{attachmentDirectory}");
        }
    }

    // Reading metadata.json is deferred until the metadata is used, since most reads never use it
    static IReadOnlyDictionary<string, string> LazyMetadata(string attachmentDirectory) =>
        new LazyMetadata(GetMetadataFile(attachmentDirectory));

    static async Task<IReadOnlyDictionary<string, string>> ReadMetadata(string attachmentDirectory, Cancel cancel = default)
    {
        var metadataFile = GetMetadataFile(attachmentDirectory);
        if (!File.Exists(metadataFile))
        {
            return MetadataSerializer.EmptyMetadata;
        }

        await using var stream = FileHelpers.OpenRead(metadataFile);
        return await MetadataSerializer.Deserialize(stream, cancel);
    }

    static string GetMetadataFile(string attachmentDirectory) =>
        Path.Combine(attachmentDirectory, "metadata.json");

    static async Task WriteMetadata(
        string attachmentDirectory,
        IReadOnlyDictionary<string, string>? metadata,
        Cancel cancel = default)
    {
        if (metadata is null)
        {
            return;
        }

        var metadataFile = GetMetadataFile(attachmentDirectory);
        // The serializer buffers its own writes
        await using var stream = FileHelpers.OpenWrite(metadataFile, FileHelpers.Unbuffered);
        await MetadataSerializer.Serialize(stream, metadata, cancel);
    }
}