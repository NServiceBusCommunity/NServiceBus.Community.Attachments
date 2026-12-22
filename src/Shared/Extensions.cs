static class Extensions
{
    public static readonly UTF8Encoding Utf8NoBOM = new(false, true);

    public static Encoding Default(this Encoding? value)
    {
        if (value is null)
        {
            return Utf8NoBOM;
        }

        return value;
    }

    public static async Task<List<T>> ToAsyncList<T>(this IAsyncEnumerable<T> enumerable)
    {
        var list = new List<T>();
        await foreach (var item in enumerable)
        {
            list.Add(item);
        }

        return list;
    }

    public static void MoveToStart(this Stream stream)
    {
        if (stream.CanSeek)
        {
            stream.Position = 0;
        }
    }

    // The same bytes a StreamWriter writes to an empty stream (the encoding's preamble, then the value),
    // encoded straight into an array of the final size, so the data is allocated once
    public static byte[] ToBytes(this string value, Encoding encoding)
    {
        var preamble = encoding.Preamble;
        var bytes = new byte[preamble.Length + encoding.GetByteCount(value)];
        preamble.CopyTo(bytes);
        encoding.GetBytes(value, bytes.AsSpan(preamble.Length));
        return bytes;
    }
}