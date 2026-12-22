static class FileHelpers
{
    static FileOptions fileOptions = FileOptions.Asynchronous | FileOptions.SequentialScan;

    // Batches writes that arrive in small pieces, such as from a pipe
    public const int WriteBufferSize = 1024 * 64;

    // For when each write is already large, such as copying from a stream of known length
    public const int Unbuffered = 0;

    // Reads larger than the buffer bypass it, so it only serves small reads.
    // A large buffer would be allocated in full to read a small file.
    const int readBufferSize = 1024 * 4;

    public const int CopyBufferSize = 1024 * 64;

    public static FileStream OpenWrite(string path, int bufferSize) =>
        new(
            path: path,
            mode: FileMode.CreateNew,
            access: FileAccess.Write,
            share: FileShare.None,
            bufferSize: bufferSize,
            options: fileOptions);

    public static StreamWriter BuildLeaveOpenWriter(this Stream input, Encoding? encoding) =>
        new(input, encoding.Default(), 1024, leaveOpen: true);

    public static void PurgeDirectory(string directory)
    {
        foreach (var subDirectory in Directory.EnumerateDirectories(directory))
        {
            Directory.Delete(subDirectory, true);
        }
    }

    public static FileStream OpenRead(string path) =>
        new(
            path: path,
            mode: FileMode.Open,
            access: FileAccess.Read,
            share: FileShare.Read,
            bufferSize: readBufferSize,
            options: fileOptions);

    public static void Copy(string sourceDirectory, string targetDirectory) =>
        CopyAll(new(sourceDirectory), new(targetDirectory));

    public static void CopyAll(DirectoryInfo source, DirectoryInfo target)
    {
        Directory.CreateDirectory(target.FullName);

        target.CreationTimeUtc = source.CreationTimeUtc;
        // Copy each file into the new directory.
        foreach (var file in source.GetFiles())
        {
            file.CopyTo(Path.Combine(target.FullName, file.Name), true);
        }

        // Copy each subdirectory using recursion.
        foreach (var directory in source.GetDirectories())
        {
            var nextTargetSubDir = target.CreateSubdirectory(directory.Name);
            CopyAll(directory, nextTargetSubDir);
        }
    }

    public static Task<byte[]> ReadBytes(Cancel cancel, string dataFile) =>
        File.ReadAllBytesAsync(dataFile, cancel);
}