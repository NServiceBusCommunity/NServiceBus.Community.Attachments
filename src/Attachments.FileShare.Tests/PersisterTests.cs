public class PersisterTests
{
    DateTime defaultTestDate = new(2000, 1, 1, 1, 1, 1, DateTimeKind.Utc);
    Dictionary<string, string> metadata = new()
        {{"key", "value"}};

    static Persister GetPersister([CallerMemberName] string? path = null)
    {
        var fileShare = Path.GetFullPath($"attachments/{path}");
        var persister = new Persister(fileShare);
        Directory.CreateDirectory(fileShare);
        persister.DeleteAllAttachments();
        return persister;
    }

    [Test]
    public async Task CopyTo()
    {
        var persister = GetPersister();
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream());
        var memoryStream = new MemoryStream();
        await persister.CopyTo("theMessageId", "theName", memoryStream);

        memoryStream.Position = 0;
        await Assert.That((int)memoryStream.GetBuffer()[0]).IsEqualTo(5);
    }

    [Test]
    public async Task GetBytes()
    {
        var persister = GetPersister();
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream(), metadata);
        byte[] bytes = await persister.GetBytes("theMessageId", "theName");
        await Assert.That((int)bytes[0]).IsEqualTo(5);
    }

    [Test]
    public async Task GetMemoryStream()
    {
        var persister = GetPersister();
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream(), metadata);
        var bytes = await persister.GetMemoryStream("theMessageId", "theName");
        await Assert.That(bytes.ReadByte()).IsEqualTo(5);
    }

    [Test]
    public async Task CaseInsensitiveRead()
    {
        var persister = GetPersister();
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream());
        byte[] bytes = await persister.GetBytes("themeSsageid", "Thename");
        await Assert.That((int)bytes[0]).IsEqualTo(5);
    }

    [Test]
    public async Task ProcessStream()
    {
        var persister = GetPersister();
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
        var persister = GetPersister();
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
        var persister = GetPersister();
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
        var persister = GetPersister();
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
        var persister = GetPersister();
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

    static byte[] ToBytes(Stream stream)
    {
        using var memoryStream = new MemoryStream();
        stream.CopyTo(memoryStream);
        return memoryStream.ToArray();
    }

    [Test]
    public async Task SaveStream()
    {
        var persister = GetPersister();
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
        var persister = GetPersister();
        await persister.SaveStream("theMessageId", "theName1", defaultTestDate, GetStream(), metadata);
        await persister.SaveStream("theMessageId", "theName2", defaultTestDate, GetStream(), metadata);
        await Verify(persister.ReadAllMessageNames("theMessageId"));
    }

    [Test]
    public async Task ReadAllMessageInfo()
    {
        var persister = GetPersister();
        await persister.SaveStream("theMessageId", "theName1", defaultTestDate, GetStream(), metadata);
        await persister.SaveStream("theMessageId", "theName2", defaultTestDate, GetStream(), metadata);
        await Verify(persister.ReadAllMessageInfo("theMessageId"))
            .IgnoreMember("Created");
    }

    [Test]
    public async Task SaveStreamFromBytes()
    {
        var persister = GetPersister();
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, new MemoryStream([1]), metadata);
        await Verify(persister.ReadAllInfo());
    }

    [Test]
    public async Task SaveString()
    {
        var persister = GetPersister();
        await persister.SaveString("theMessageId", "theName", defaultTestDate, "foo", null, metadata);
        await Verify(persister.ReadAllInfo());
    }

    [Test]
    public async Task SaveStringEncoding()
    {
        var persister = GetPersister();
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
        var persister = GetPersister();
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
        var persister = GetPersister();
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
        var persister = GetPersister();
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
        var persister = GetPersister();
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
        var persister = GetPersister();
        await persister.SaveStream("theSourceMessageId", "theName1", defaultTestDate, GetStream(), metadata);
        await persister.Duplicate("theSourceMessageId", "theName1", "theTargetMessageId", "theName2");
        var info = await persister
            .ReadAllInfo()
            .ToAsyncList();
        await Assert.That(info[1].Created).IsEqualTo(info[0].Created);
        await Verify(info.Where(_ => _.MessageId == "theTargetMessageId"))
            .IgnoreMember("Created");
    }

    [Test]
    public async Task CleanupItemsOlderThan()
    {
        var persister = GetPersister();
        await persister.SaveStream("theMessageId1", "theName", defaultTestDate, GetStream());
        await persister.SaveStream("theMessageId2", "theName", defaultTestDate.AddYears(2), GetStream());
        persister.CleanupItemsOlderThan(new(2001, 1, 1, 1, 1, 1));
        await Verify(persister.ReadAllInfo());
    }

    [Test]
    public async Task SaveExistingThrows()
    {
        var persister = GetPersister();
        await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream(), metadata);
        var exception = await Catch(() => persister.SaveStream("theMessageId", "theName", defaultTestDate.AddDays(1), GetStream(6)));
        await Assert.That(exception.Message).StartsWith("Attachment already exists. MessageId:theMessageId, Name:theName");

        // The failed save leaves the original attachment untouched, with no second expiry file
        var attachment = await persister.GetBytes("theMessageId", "theName");
        await Assert.That((int)attachment.Bytes[0]).IsEqualTo(5);
        await Assert.That(attachment.Metadata["key"]).IsEqualTo("value");
        var directory = Path.GetFullPath("attachments/SaveExistingThrows/theMessageId/theName");
        await Assert.That(Directory.GetFiles(directory, "*.expiry").Length).IsEqualTo(1);
    }

    [Test]
    public async Task ConcurrentSavesOnlyOneSucceeds()
    {
        var persister = GetPersister();
        var saves = Enumerable.Range(0, 10)
            .Select(_ => Task.Run(async () =>
            {
                try
                {
                    await persister.SaveStream("theMessageId", "theName", defaultTestDate, GetStream((byte) _));
                    return null;
                }
                catch (Exception exception)
                {
                    return exception;
                }
            }));
        var exceptions = await Task.WhenAll(saves);
        await Assert.That(exceptions.Count(_ => _ == null)).IsEqualTo(1);
        foreach (var exception in exceptions.Where(_ => _ != null))
        {
            await Assert.That(exception!.Message).StartsWith("Attachment already exists.");
        }
    }

    [Test]
    public async Task ReadMissingThrows()
    {
        var persister = GetPersister();
        await persister.SaveStream("theMessageId", "otherName", defaultTestDate, GetStream());
        var reads = new List<Func<Task>>
        {
            () => persister.GetBytes("theMessageId", "theName"),
            () => persister.GetMemoryStream("theMessageId", "theName"),
            () => persister.GetStream("theMessageId", "theName"),
            () => persister.CopyTo("theMessageId", "theName", new MemoryStream()),
            () => persister.ProcessStream("theMessageId", "theName", (_, _) => Task.CompletedTask),
            () => persister.GetBytes("missingMessageId", "theName"),
            () => persister.GetStream("missingMessageId", "theName")
        };
        foreach (var read in reads)
        {
            var exception = await Catch(read);
            await Assert.That(exception.Message).StartsWith("Could not find attachment. MessageId:");
        }
    }

    [Test]
    public async Task MetadataReadOnUse()
    {
        var persister = GetPersister();
        await persister.SaveStream("theMessageId", "withMetadata", defaultTestDate, GetStream(), metadata);
        await persister.SaveStream("theMessageId", "withoutMetadata", defaultTestDate, GetStream());

        await using (var attachment = await persister.GetStream("theMessageId", "withMetadata"))
        {
            await Assert.That(attachment.Metadata["key"]).IsEqualTo("value");
            await Assert.That(attachment.Metadata.Count).IsEqualTo(1);
        }

        await using (var attachment = await persister.GetStream("theMessageId", "withoutMetadata"))
        {
            await Assert.That(attachment.Metadata.Count).IsEqualTo(0);
        }

        var bytes = await persister.GetBytes("theMessageId", "withMetadata");
        await Assert.That(bytes.Metadata.ContainsKey("key")).IsTrue();

        await persister.ProcessStreams("theMessageId", async (attachment, _) =>
        {
            var expected = attachment.Name == "withMetadata" ? 1 : 0;
            await Assert.That(attachment.Metadata.Count).IsEqualTo(expected);
        });
    }

    [Test]
    public async Task SaveStreamThatCannotSeek()
    {
        var persister = GetPersister();
        var data = new byte[200 * 1024];
        Random.Shared.NextBytes(data);
        // No backpressure, so the whole payload can be written before anything reads it
        var pipe = new System.IO.Pipelines.Pipe(new(pauseWriterThreshold: 0));
        await pipe.Writer.WriteAsync(data);
        await pipe.Writer.CompleteAsync();
        var stream = pipe.Reader.AsStream();
        await Assert.That(stream.CanSeek).IsFalse();

        await persister.SaveStream("theMessageId", "theName", defaultTestDate, stream);

        var result = await persister.GetBytes("theMessageId", "theName");
        await Assert.That(result.Bytes.SequenceEqual(data)).IsTrue();
    }

    [Test]
    public async Task SaveLargeString()
    {
        var persister = GetPersister();
        var value = string.Concat(Enumerable.Repeat("Größe ", 10_000));
        await persister.SaveString("theMessageId", "theName", defaultTestDate, value);

        var result = await persister.GetString("theMessageId", "theName", null);
        await Assert.That(result.Value).IsEqualTo(value);
    }

    static async Task<Exception> Catch(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            return exception;
        }

        throw new("Expected an exception");
    }

    static Stream GetStream(byte content = 5)
    {
        var stream = new MemoryStream();
        stream.WriteByte(content);
        stream.Position = 0;
        return stream;
    }
}
