public class PersisterTests
{
    DateTime defaultTestDate = new(2000, 1, 1, 1, 1, 1, DateTimeKind.Utc);
    Dictionary<string, string> metadata = new()
        {{"key", "value"}};

    static async Task<Persister> GetPersister([CallerMemberName] string name = "")
    {
        var container = await Containers.Build($"persister-{name}");
        return new(container);
    }

    [Test]
    public async Task CopyTo()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream());
        var memoryStream = new MemoryStream();
        await persister.CopyTo("theMessageId", "theName", memoryStream);

        memoryStream.Position = 0;
        await Assert.That((int)memoryStream.GetBuffer()[0]).IsEqualTo(5);
    }

    [Test]
    public async Task GetBytes()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream(), metadata);
        var result = await persister.GetBytes("theMessageId", "theName");
        await Assert.That((int)result.Bytes[0]).IsEqualTo(5);
        await Assert.That(result.Metadata["key"]).IsEqualTo("value");
    }

    [Test]
    public async Task GetMemoryStream()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream(), metadata);
        var bytes = await persister.GetMemoryStream("theMessageId", "theName");
        await Assert.That(bytes.ReadByte()).IsEqualTo(5);
    }

    [Test]
    public async Task GetAttachmentStream()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream(), metadata);
        await using var stream = await persister.GetStream("theMessageId", "theName");
        await Assert.That(stream.Length).IsEqualTo(1);
        await Assert.That(stream.ReadByte()).IsEqualTo(5);
        await Assert.That(stream.Name).IsEqualTo("theName");
        await Assert.That(stream.Metadata["key"]).IsEqualTo("value");
    }

    [Test]
    public async Task CaseInsensitiveRead()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream());
        var result = await persister.GetBytes("themeSsageid", "Thename");
        await Assert.That((int)result.Bytes[0]).IsEqualTo(5);
        await Assert.That(result.Name).IsEqualTo("theName");
    }

    [Test]
    public async Task NamesNeedingEscape()
    {
        var persister = await GetPersister();
        var messageId = "a/b?c#d%e";
        var name = "../ünïcode name.";
        await persister.SaveString(messageId, name, defaultTestDate, "content", null, metadata);
        await persister.SaveString(messageId, "other", defaultTestDate, "content");
        var result = await persister.GetString(messageId, name);
        await Assert.That(result.Value).IsEqualTo("content");
        await Assert.That(result.Name).IsEqualTo(name);
        var names = await persister.ReadAllMessageNames(messageId).ToAsyncList();
        await Assert.That(names).IsEquivalentTo(["other", name]);
        // a message id that is a prefix of another does not see its attachments
        await Assert.That(await persister.ReadAllMessageNames("a").ToAsyncList()).IsEmpty();
    }

    [Test]
    public async Task SaveExistingThrows()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream(1));
        var exception = await Assert.ThrowsAsync<Exception>(
            () => persister.SaveStream("theMessageId", "THENAME", defaultTestDate, GetStream(2)));
        await Assert.That(exception!.Message).IsEqualTo("Attachment already exists. MessageId:theMessageId, Name:THENAME");
        var result = await persister.GetBytes("theMessageId", "theName");
        await Assert.That((int)result.Bytes[0]).IsEqualTo(1);
    }

    // Larger than a single upload request, so it is staged in blocks and the existence check happens
    // when the blocks are committed.
    [Test]
    public async Task SaveLargeNonSeekableStream()
    {
        var persister = await GetPersister();
        var data = new byte[20 * 1024 * 1024];
        Random.Shared.NextBytes(data);
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, new NonSeekableStream(data), metadata);
        var result = await persister.GetBytes("theMessageId", "theName");
        await Assert.That(result.Bytes.SequenceEqual(data)).IsTrue();
        await Assert.That(result.Metadata["key"]).IsEqualTo("value");

        var exception = await Assert.ThrowsAsync<Exception>(
            () => persister.SaveStream("theMessageId", "theName", defaultTestDate, new NonSeekableStream(new byte[data.Length])));
        await Assert.That(exception!.Message).IsEqualTo("Attachment already exists. MessageId:theMessageId, Name:theName");
        result = await persister.GetBytes("theMessageId", "theName");
        await Assert.That(result.Bytes.SequenceEqual(data)).IsTrue();
    }

    [Test]
    public async Task GetMissingThrows()
    {
        var persister = await GetPersister();
        var exception = await Assert.ThrowsAsync<Exception>(
            () => persister.GetBytes("theMessageId", "theName"));
        await Assert.That(exception!.Message).IsEqualTo("Could not find attachment. MessageId:theMessageId, Name:theName");
    }

    [Test]
    public async Task MetadataTooLarge()
    {
        var persister = await GetPersister();
        var large = new Dictionary<string, string>
        {
            {"key", new('a', 9000)}
        };
        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream(), large));
        await Assert.That(exception!.Message).StartsWith("Attachment metadata is too large.");
        await Assert.That(await persister.ReadAllInfo().ToAsyncList()).IsEmpty();
    }

    [Test]
    public async Task OpenSaveStream()
    {
        var persister = await GetPersister();
        await using (var stream = await persister.OpenSaveStream("theMessageId", "theName", defaultTestDate, metadata))
        {
            await stream.WriteAsync(new byte[] {1, 2, 3});
        }

        var result = await persister.GetBytes("theMessageId", "theName");
        await Assert.That(result.Bytes).IsEquivalentTo(new byte[] {1, 2, 3});
        await Verify(persister.ReadAllInfo());
    }

    [Test]
    public async Task OpenSaveStreamExistingThrows()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream(1));
        var exception = await Assert.ThrowsAsync<Exception>(
            () => persister.OpenSaveStream("theMessageId", "theName", defaultTestDate));
        await Assert.That(exception!.Message).IsEqualTo("Attachment already exists. MessageId:theMessageId, Name:theName");
        var result = await persister.GetBytes("theMessageId", "theName");
        await Assert.That((int)result.Bytes[0]).IsEqualTo(1);
    }

    [Test]
    public async Task ProcessStream()
    {
        var persister = await GetPersister();
        var count = 0;
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream());
        await persister.ProcessStream("theMessageId", "theName",
            action: async (stream, _) =>
            {
                count++;
                var array = ToBytes(stream);
                await Assert.That((int)array[0]).IsEqualTo(5);
            });
        await Assert.That(count).IsEqualTo(1);
    }

    [Test]
    public async Task ProcessStreams()
    {
        var persister = await GetPersister();
        var count = 0;
        await persister.SaveStream("theMessageId", "theName1", defaultTestDate, GetStream(1));
        await persister.SaveStream("theMessageId", "theName2", defaultTestDate, GetStream(2));
        await persister.ProcessStreams("theMessageId",
            action: async (stream, _) =>
            {
                count++;
                var array = ToBytes(stream);
                if (count == 1)
                {
                    await Assert.That((int)array[0]).IsEqualTo(1);
                    await Assert.That(stream.Name).IsEqualTo("theName1");
                }

                if (count == 2)
                {
                    await Assert.That((int)array[0]).IsEqualTo(2);
                    await Assert.That(stream.Name).IsEqualTo("theName2");
                }
            });
        await Assert.That(count).IsEqualTo(2);
    }

    [Test]
    public async Task GetMultipleStreams()
    {
        var persister = await GetPersister();
        var count = 0;
        await persister.SaveStream("theMessageId", "theName1", defaultTestDate, GetStream(1), metadata);
        await persister.SaveStream("theMessageId", "theName2", defaultTestDate, GetStream(2), metadata);
        await foreach (var attachment in persister.GetStreams("theMessageId"))
        {
            var array = ToBytes(attachment);
            await Assert.That(attachment.Name is "theName1" or "theName2").IsTrue();
            await Assert.That(array[0] == 1 || array[0] == 2).IsTrue();
            Interlocked.Increment(ref count);
        }

        await Assert.That(count).IsEqualTo(2);
    }

    [Test]
    public async Task GetMultipleBytes()
    {
        var persister = await GetPersister();
        var count = 0;
        await persister.SaveStream("theMessageId", "theName1", defaultTestDate, GetStream(1), metadata);
        await persister.SaveStream("theMessageId", "theName2", defaultTestDate, GetStream(2), metadata);
        await foreach (var attachment in persister.GetBytes("theMessageId"))
        {
            await Assert.That(attachment.Name is "theName1" or "theName2").IsTrue();
            await Assert.That(attachment.Bytes[0] == 1 || attachment.Bytes[0] == 2).IsTrue();
            Interlocked.Increment(ref count);
        }

        await Assert.That(count).IsEqualTo(2);
    }

    [Test]
    public async Task GetMultipleStrings()
    {
        var persister = await GetPersister();
        var count = 0;
        await persister.SaveString("theMessageId", "theName1", defaultTestDate, "a", null, metadata);
        await persister.SaveString("theMessageId", "theName2", defaultTestDate, "b", null, metadata);
        await foreach (var attachment in persister.GetStrings("theMessageId"))
        {
            await Assert.That(attachment.Name is "theName1" or "theName2").IsTrue();
            await Assert.That(attachment.Value is "a" or "b").IsTrue();
            Interlocked.Increment(ref count);
        }

        await Assert.That(count).IsEqualTo(2);
    }

    [Test]
    public async Task NoAttachmentsForMessage()
    {
        var persister = await GetPersister();
        await Assert.That(await persister.GetBytes("theMessageId").ToAsyncList()).IsEmpty();
        await Assert.That(await persister.ReadAllMessageInfo("theMessageId").ToAsyncList()).IsEmpty();
    }

    static byte[] ToBytes(Stream stream)
    {
        using var memoryStream = new MemoryStream();
        stream.CopyTo(memoryStream);
        return memoryStream.ToArray();
    }

    [Test]
    public async Task SaveStream()
    {
        var persister = await GetPersister();
        await persister.SaveStream(
            messageId: "theMessageId", "theName",
            expiry: defaultTestDate,
            stream: GetStream(),
            metadata: metadata);
        await Verify(persister.ReadAllInfo());
    }

    [Test]
    public async Task ReadAllMessageNames()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theMessageId", "theName1", defaultTestDate, GetStream(), metadata);
        await persister.SaveStream("theMessageId", "theName2", defaultTestDate, GetStream(), metadata);
        await Verify(persister.ReadAllMessageNames("theMessageId"));
    }

    [Test]
    public async Task ReadAllMessageInfo()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theMessageId", "theName1", defaultTestDate, GetStream(), metadata);
        await persister.SaveStream("theMessageId", "theName2", defaultTestDate, GetStream(), metadata);
        await Verify(persister.ReadAllMessageInfo("theMessageId"))
            .IgnoreMember("Created");
    }

    [Test]
    public async Task SaveStreamFromBytes()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, new MemoryStream([1]), metadata);
        await Verify(persister.ReadAllInfo());
    }

    [Test]
    public async Task SaveString()
    {
        var persister = await GetPersister();
        await persister.SaveString("theMessageId", "theName", defaultTestDate, "foo", null, metadata);
        await Verify(persister.ReadAllInfo());
    }

    [Test]
    public async Task SaveStringEncoding()
    {
        var persister = await GetPersister();
        var expected = "¡™£¢∞§¶•ªº–≠";
        var encoding = new UTF8Encoding(true);
        await persister.SaveString("theMessageId", "theName", defaultTestDate, expected, encoding, metadata);
        var result = await persister.GetString("theMessageId", "theName", encoding);
        var attachmentBytes = await persister.GetBytes("theMessageId", "theName");
        var bytes = attachmentBytes.Bytes;
        await Assert.That(bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF).IsTrue().Because("Expected a BOM");
        await Assert.That(result.Value).IsEqualTo(expected);
    }

    [Test]
    public async Task DiffEncoding()
    {
        var persister = await GetPersister();
        var encoding = Encoding.BigEndianUnicode;
        await persister.SaveString("theMessageId", "theName", defaultTestDate, "Sample", encoding, metadata);
        var result = await persister.GetString("theMessageId", "theName", null);
        var encodingName = result.Metadata["encoding"];
        await Assert.That(encoding.WebName).IsEqualTo(encodingName);
        await Assert.That(result).IsEqualTo("Sample");
    }

    [Test]
    public async Task DiffEncodingOverride()
    {
        var persister = await GetPersister();
        var encoding = Encoding.BigEndianUnicode;
        await persister.SaveString("theMessageId", "theName", defaultTestDate, "Sample", encoding, metadata);
        var result = await persister.GetString("theMessageId", "theName", Encoding.Latin1);
        var encodingName = result.Metadata["encoding"];
        await Assert.That(encoding.WebName).IsEqualTo(encodingName);
        await Assert.That(result).IsEqualTo("Sample");
    }

    [Test]
    public async Task DuplicateAll()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theSourceMessageId", "theName1", defaultTestDate, GetStream(), metadata);
        await persister.SaveStream("theSourceMessageId", "theName2", defaultTestDate, GetStream(), metadata);
        var names = await persister.Duplicate("theSourceMessageId", "theTargetMessageId");
        var info = await persister
            .ReadAllInfo()
            .ToAsyncList();
        await Assert.That(info[2].Created).IsEqualTo(info[0].Created);
        await Verify(
                new
                {
                    names,
                    info = info.Where(_ => _.MessageId == "theTargetMessageId").ToList()
                })
            .IgnoreMember("Created");
    }

    [Test]
    public async Task Duplicate()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theSourceMessageId", "theName1", defaultTestDate, GetStream(), metadata);
        await persister.SaveStream("theSourceMessageId", "theName2", defaultTestDate, GetStream(), metadata);
        await persister.Duplicate("theSourceMessageId", "theName1", "theTargetMessageId");
        var info = await persister
            .ReadAllInfo()
            .ToAsyncList();
        await Assert.That(info[2].Created).IsEqualTo(info[0].Created);
        await Verify(info.Where(_ => _.MessageId == "theTargetMessageId"))
            .IgnoreMember("Created");
    }

    [Test]
    public async Task DuplicateWithRename()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theSourceMessageId", "theName1", defaultTestDate, GetStream(7), metadata);
        await persister.Duplicate("theSourceMessageId", "theName1", "theTargetMessageId", "theName2");
        var info = await persister
            .ReadAllInfo()
            .ToAsyncList();
        await Assert.That(info[1].Created).IsEqualTo(info[0].Created);
        var copy = await persister.GetBytes("theTargetMessageId", "theName2");
        await Assert.That((int)copy.Bytes[0]).IsEqualTo(7);
        await Verify(info.Where(_ => _.MessageId == "theTargetMessageId"))
            .IgnoreMember("Created");
    }

    [Test]
    public async Task DuplicateToExistingThrows()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theSourceMessageId", "theName", defaultTestDate, GetStream(1));
        await persister.SaveStream("theTargetMessageId", "theName", defaultTestDate, GetStream(2));
        var exception = await Assert.ThrowsAsync<Exception>(
            () => persister.Duplicate("theSourceMessageId", "theName", "theTargetMessageId"));
        await Assert.That(exception!.Message).IsEqualTo("Attachment already exists. MessageId:theTargetMessageId, Name:theName");
        var result = await persister.GetBytes("theTargetMessageId", "theName");
        await Assert.That((int)result.Bytes[0]).IsEqualTo(2);
    }

    [Test]
    public async Task DuplicateMissingThrows()
    {
        var persister = await GetPersister();
        var exception = await Assert.ThrowsAsync<Exception>(
            () => persister.Duplicate("theSourceMessageId", "theName", "theTargetMessageId"));
        await Assert.That(exception!.Message).IsEqualTo("Could not find attachment. MessageId:theSourceMessageId, Name:theName");
    }

    [Test]
    public async Task CleanupItemsOlderThan()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theMessageId1", "theName", defaultTestDate, GetStream());
        await persister.SaveStream("theMessageId2", "theName", defaultTestDate.AddYears(2), GetStream());
        var cleanupCount = await persister.CleanupItemsOlderThan(new(2001, 1, 1, 1, 1, 1, DateTimeKind.Utc));
        var result = await persister.ReadAllInfo().ToAsyncList();
        await Verify(new {cleanupCount, result});
    }

    [Test]
    public async Task DeleteAttachments()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theMessageId1", "theName1", defaultTestDate, GetStream());
        await persister.SaveStream("theMessageId1", "theName2", defaultTestDate, GetStream());
        await persister.SaveStream("theMessageId2", "theName", defaultTestDate, GetStream());
        var count = await persister.DeleteAttachments("theMessageId1");
        await Assert.That(count).IsEqualTo(2);
        var remaining = await persister.ReadAllInfo().ToAsyncList();
        await Assert.That(remaining.Single().MessageId).IsEqualTo("theMessageId2");
    }

    // Blobs that the persister did not write are not attachments, so they are not read or deleted.
    [Test]
    public async Task OtherBlobsAreIgnored()
    {
        var container = await Containers.Build("persister-OtherBlobsAreIgnored");
        var persister = new Persister(container);
        await container.UploadBlobAsync("theMessageId/notAnAttachment", BinaryData.FromString("other"));
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream());

        await Assert.That(await persister.ReadAllMessageNames("theMessageId").ToAsyncList()).IsEquivalentTo(["theName"]);
        var count = await persister.PurgeItems();
        await Assert.That(count).IsEqualTo(1);
        var exists = await container.GetBlobClient("theMessageId/notAnAttachment").ExistsAsync();
        await Assert.That(exists.Value).IsTrue();
    }

    [Test]
    public async Task PurgeItems()
    {
        var persister = await GetPersister();
        await persister.SaveStream("theMessageId1", "theName", defaultTestDate, GetStream());
        await persister.SaveStream("theMessageId2", "theName", defaultTestDate.AddYears(2), GetStream());
        var count = await persister.PurgeItems();
        await Assert.That(count).IsEqualTo(2);
        await Assert.That(await persister.ReadAllInfo().ToAsyncList()).IsEmpty();
    }

    static Stream GetStream(byte content = 5)
    {
        var stream = new MemoryStream();
        stream.WriteByte(content);
        stream.Position = 0;
        return stream;
    }

    class NonSeekableStream(byte[] data) :
        MemoryStream(data, writable: false)
    {
        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();
    }
}
