using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace NServiceBus.Attachments.FileShare
#if Raw
    .Raw
#endif
    ;

// Reads metadata.json on first use, so a read that never uses the metadata
// skips looking for the file. Most attachments have no metadata file.
sealed class LazyMetadata(string file) :
    IReadOnlyDictionary<string, string>
{
    Lazy<IReadOnlyDictionary<string, string>> value = new(() => Read(file));

    static IReadOnlyDictionary<string, string> Read(string file)
    {
        string json;
        try
        {
            json = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return MetadataSerializer.EmptyMetadata;
        }

        return MetadataSerializer.Deserialize(json);
    }

    public IEnumerator<KeyValuePair<string, string>> GetEnumerator() =>
        value.Value.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() =>
        GetEnumerator();

    public int Count => value.Value.Count;

    public bool ContainsKey(string key) =>
        value.Value.ContainsKey(key);

    public bool TryGetValue(string key, [MaybeNullWhen(false)] out string result) =>
        value.Value.TryGetValue(key, out result);

    public string this[string key] => value.Value[key];

    public IEnumerable<string> Keys => value.Value.Keys;

    public IEnumerable<string> Values => value.Value.Values;
}
