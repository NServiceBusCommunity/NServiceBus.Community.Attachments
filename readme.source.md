# <img src="/src/icon.png" height="25px"> NServiceBus.Community.Attachments

[![Build status](https://github.com/NServiceBusCommunity/NServiceBus.Community.Attachments/actions/workflows/build.yml/badge.svg)](https://github.com/NServiceBusCommunity/NServiceBus.Community.Attachments/actions/workflows/build.yml)
[![NuGet Status](https://img.shields.io/nuget/v/NServiceBus.Community.Attachments.FileShare.svg?label=Attachments.FileShare)](https://www.nuget.org/packages/NServiceBus.Community.Attachments.FileShare/)
[![NuGet Status](https://img.shields.io/nuget/v/NServiceBus.Community.Attachments.FileShare.Raw.svg?label=Attachments.FileShare.Raw)](https://www.nuget.org/packages/NServiceBus.Community.Attachments.FileShare.Raw/)
[![NuGet Status](https://img.shields.io/nuget/v/NServiceBus.Community.Attachments.Sql.svg?label=Attachments.Sql)](https://www.nuget.org/packages/NServiceBus.Community.Attachments.Sql/)
[![NuGet Status](https://img.shields.io/nuget/v/NServiceBus.Community.Attachments.Sql.Raw.svg?label=Attachments.Sql.Raw)](https://www.nuget.org/packages/NServiceBus.Community.Attachments.Sql.Raw/)
[![NuGet Status](https://img.shields.io/nuget/v/NServiceBus.Community.Attachments.AzureBlob.svg?label=Attachments.AzureBlob)](https://www.nuget.org/packages/NServiceBus.Community.Attachments.AzureBlob/)
[![NuGet Status](https://img.shields.io/nuget/v/NServiceBus.Community.Attachments.AzureBlob.Raw.svg?label=Attachments.AzureBlob.Raw)](https://www.nuget.org/packages/NServiceBus.Community.Attachments.AzureBlob.Raw/)

Adds a streaming based attachment functionality to [NServiceBus](https://docs.particular.net/nservicebus/).

**See [Milestones](../../milestones?state=closed) for release notes.**

<!--- StartOpenCollectiveBackers -->

[Already a Patron? skip past this section](#endofbacking)


## Community backed

**It is expected that all developers [become a Patron](https://opencollective.com/nservicebuscommunity/contribute/patron-6976) to use NServiceBus Community Extensions. [Go to licensing FAQ](https://github.com/NServiceBusCommunity/Home/#licensingpatron-faq)**


### Sponsors

Support this project by [becoming a Sponsor](https://opencollective.com/nservicebuscommunity/contribute/sponsor-6972). The company avatar will show up here with a website link. The avatar will also be added to all GitHub repositories under the [NServiceBusCommunity organization](https://github.com/NServiceBusCommunity).


### Patrons

Thanks to all the backing developers. Support this project by [becoming a patron](https://opencollective.com/nservicebuscommunity/contribute/patron-6976).

<img src="https://opencollective.com/nservicebuscommunity/tiers/patron.svg?width=890&avatarHeight=60&button=false">

<a href="#" id="endofbacking"></a>

<!--- EndOpenCollectiveBackers -->


toc


## NuGet packages

 * https://www.nuget.org/packages/NServiceBus.Community.Attachments.FileShare
 * https://www.nuget.org/packages/NServiceBus.Community.Attachments.FileShare.Raw
 * https://www.nuget.org/packages/NServiceBus.Community.Attachments.Sql
 * https://www.nuget.org/packages/NServiceBus.Community.Attachments.Sql.Raw
 * https://www.nuget.org/packages/NServiceBus.Community.Attachments.AzureBlob
 * https://www.nuget.org/packages/NServiceBus.Community.Attachments.AzureBlob.Raw


## How it works

Attachment data is written to storage (SQL, a file share, or Azure Blob Storage) when a message is sent. Only the message itself goes through the transport. The receiving endpoint reads attachment data from storage on demand.

```mermaid
sequenceDiagram
    participant Sender as Sending endpoint
    participant Storage as Attachment storage (SQL/FileShare/Azure Blob)
    participant Transport
    participant Receiver as Receiving endpoint
    Sender->>Storage: Write attachment data
    Sender->>Transport: Send message (no attachment data)
    Transport->>Receiver: Deliver message
    Receiver->>Storage: Read attachments on demand
```


## Compared to the claim check (formerly the DataBus)

This project delivers similar functionality to the NServiceBus [claim check](https://docs.particular.net/nservicebus/messaging/claimcheck/). NServiceBus 10 moved the DataBus out of the core package into [NServiceBus.ClaimCheck](https://www.nuget.org/packages/NServiceBus.ClaimCheck/) and renamed it the claim check, for example `DataBusProperty<T>` became `ClaimCheckProperty<T>`. Attachments behave differently in some ways, described below. The [benchmarks](/docs/benchmarks.md#compared-with-the-claim-check) compare the two.


### Read on demand

With the claim check all binary data is read every message received. This is irrespective of if the receiving endpoint requires that data. With NServiceBus.Attachments data is explicitly read on demand, so if data is not required there is no performance impact. NServiceBus.Attachments also supports processing all data items via an `IAsyncEnumerable`.


### Memory usage

With the claim check each property is serialized into memory when sent, and read back and deserialized in full when received. So the whole value is in memory on both sides. With NServiceBus.Attachments data can be streamed and processed in an async manner. This can significantly decrease the memory pressure on an endpoint.


### Variety of data APIs

The claim check stores typed message properties: a `ClaimCheckProperty<T>`, or a property matched by a convention, of any type its serializer supports. The default serializer is System.Text.Json, so a byte array is stored as base64. NServiceBus.Attachments supports reading and writing using streams, byte arrays, strings, or typed values as JSON with `AddJson` and `GetJson`, which stream the JSON to and from storage.


### API ergonomics

Sending and receiving a PDF with the claim check:

```cs
public class CreateReport : ICommand
{
    public ClaimCheckProperty<byte[]> Pdf { get; set; }
}

// Sending handler
await context.Send(
    new CreateReport
    {
        Pdf = new(pdfBytes)
    });

// Receiving handler. Pdf was read from storage before Handle was called
var pdf = message.Pdf.Value;
```

And with Attachments:

```cs
public class CreateReport : ICommand;

// Sending handler
var options = new SendOptions();
options.Attachments().AddBytes("pdf", pdfBytes);
await context.Send(new CreateReport(), options);

// Receiving handler. Nothing is read from storage until this line
byte[] pdf = await context.Attachments().GetBytes("pdf", context.CancellationToken);
```

<table>
<tr>
<th width="20%"></th>
<th width="40%">Claim check</th>
<th width="40%">Attachments</th>
</tr>
<tr>
<td>Where the data is declared</td>
<td>A property on the message type, so message assemblies reference <code>NServiceBus.ClaimCheck</code> (unless a convention is used)</td>
<td>Added by name to <code>SendOptions</code>, <code>PublishOptions</code> or <code>ReplyOptions</code>. Message types are unchanged</td>
</tr>
<tr>
<td>Data types</td>
<td>Any type the serializer supports, as top level properties of the message</td>
<td>Streams, byte arrays, strings, files, and any type as JSON with <code>AddJson</code> and <code>GetJson</code></td>
</tr>
<tr>
<td>Number of items</td>
<td>One per claim check property declared on the message class, so the number is set when the class is written</td>
<td>Any number per message, including a number only known at runtime (<code>Add(AttachmentFactory)</code>)</td>
</tr>
<tr>
<td>Reading</td>
<td>Every property is read and deserialized before the handler runs</td>
<td>Read when the handler asks, as bytes, a string, a stream, <code>CopyTo</code> a target stream, or one at a time with <code>ProcessStreams</code></td>
</tr>
<tr>
<td>Writing large data</td>
<td>Serialized into memory first</td>
<td>Written to storage as it is produced, with <code>AddStream</code> and <code>System.IO.Pipelines</code></td>
</tr>
<tr>
<td>Metadata</td>
<td>None</td>
<td>A string dictionary per attachment</td>
</tr>
<tr>
<td>Lifetime</td>
<td>Time to be received is passed to storage. <code>FileShareClaimCheck</code> never deletes files. <code>AzureClaimCheck</code> records a <code>ValidUntilUtc</code> blob metadata value when the message has one, and leaves deletion to the storage account</td>
<td><code>timeToKeep</code> per endpoint or per attachment, and a cleanup task that deletes expired data</td>
</tr>
<tr>
<td>Forwarding data to another message</td>
<td>The value is uploaded again</td>
<td><code>DuplicateIncoming</code> and <code>AddFromIncoming</code> copy inside the storage</td>
</tr>
<tr>
<td>Reading another message's data</td>
<td>No API for it</td>
<td>The <code>ForMessage</code> APIs, for example <code>GetBytesForMessage</code></td>
</tr>
<tr>
<td>Transactions</td>
<td>Writes suppress the ambient transaction</td>
<td>SQL writes can share the transport or persistence transaction, so they roll back with the handler</td>
</tr>
<tr>
<td>Unit testing</td>
<td>Set the property on the message</td>
<td>Inject a mock for incoming attachments, and read outgoing attachments from the recorded send options</td>
</tr>
<tr>
<td>Use outside of NServiceBus</td>
<td>Not supported</td>
<td>The Raw packages</td>
</tr>
<tr>
<td>Storage</td>
<td>File share and Azure Blob Storage, or a custom <code>IClaimCheck</code></td>
<td>SQL Server, file share and Azure Blob Storage</td>
</tr>
</table>

The claim check is simpler when one small value of the message belongs with the message contract: the data is a typed property, handlers do nothing to read it, and tests set the property. Attachments suit data that is large, optional for some handlers, or of a number not known at compile time. They also suit data that needs metadata, a lifetime, or forwarding to other messages.


### Performance

Compared with the file share claim check, `FileShareClaimCheck` in [NServiceBus.ClaimCheck](https://www.nuget.org/packages/NServiceBus.ClaimCheck/). Each run sends a byte array and reads it back, as a byte array with the claim check and as a stream with Attachments. The claim check also serializes the byte array to JSON as base64, so it stores a third more data. The lowest for each payload is in bold. See the [full results](/docs/benchmarks.md#fileshare-nservicebusclaimcheck).

Time:

| Payload | Claim check | Attachments |
|---|---:|---:|
| 1 KB | **0.55 ms** | 1.17 ms |
| 100 KB | **0.72 ms** | 1.22 ms |
| 1 MB | 2.08 ms | **1.51 ms** |
| 10 MB | 17.9 ms | **5.23 ms** |

Memory allocated:

| Payload | Claim check | Attachments |
|---|---:|---:|
| 1 KB | 10 KB | **7 KB** |
| 100 KB | 237 KB | **7 KB** |
| 1 MB | 2.3 MB | **7 KB** |
| 10 MB | 23.3 MB | **7 KB** |

The claim check is faster for payloads up to 100 KB, because it writes one file where Attachments create a directory, a data file and an expiry file. From 1 MB Attachments are faster, about three times faster at 10 MB. Attachments allocate about 7 KB whatever the payload size, where from 100 KB the claim check allocates more than twice the payload.


## Compared to the Azure Storage claim check (formerly the DataBus)

The claim check for Azure Blob Storage is `AzureClaimCheck`, in [NServiceBus.DataBus.AzureBlobStorage](https://www.nuget.org/packages/NServiceBus.DataBus.AzureBlobStorage/). Version 7 of that package replaced `AzureDataBus` with `AzureClaimCheck`, but the package kept its DataBus name. The [Azure Blob Storage](/docs/azureblob.md) implementation of Attachments stores to the same service, with the same differences in behavior as [Compared to the claim check](#compared-to-the-claim-check-formerly-the-databus).


### Performance

Each run sends a byte array and reads it back, as a byte array with the claim check and as a stream with Attachments, against [Azurite](https://learn.microsoft.com/azure/storage/common/storage-use-azurite) started with `--inMemoryPersistence` on the same machine. So there is no network or disk on the storage side, and a real storage account adds a round trip to every request. The lowest for each payload is in bold. See the [full results](/docs/benchmarks.md#azure-blob-storage-nservicebusdatabusazureblobstorage).

Time:

| Payload | Claim check | Attachments |
|---|---:|---:|
| 1 KB | 1.68 ms | **1.10 ms** |
| 100 KB | 1.79 ms | **1.34 ms** |
| 1 MB | 9.15 ms | **5.88 ms** |
| 10 MB | 47.6 ms | **28.9 ms** |

Memory allocated:

| Payload | Claim check | Attachments |
|---|---:|---:|
| 1 KB | 51 KB | **39 KB** |
| 100 KB | 283 KB | **40 KB** |
| 1 MB | 2.4 MB | **46 KB** |
| 10 MB | 23.5 MB | **115 KB** |

Attachments are faster at every payload size, and allocate at most 115 KB, where the claim check allocates more than twice the payload. The claim check also reads the whole blob into a pooled buffer before it deserializes it. The pool reuses those buffers, so they don't show in these numbers, but the whole payload is in memory on every receive.


## SQL Server performance

There is no claim check for SQL Server to compare with. Particular ships claim check storage for a file share, in NServiceBus.ClaimCheck, and for Azure Blob Storage, in NServiceBus.DataBus.AzureBlobStorage, but none for SQL Server. Without Attachments, the nearest option on SQL Server is to put the data in the message body. With the SQL Server transport the body is a column of the queue table, so the whole payload is read on every receive, and copied with the message to the audit and error queues. A byte array in a JSON message body is also stored as base64, a third larger.

Each run saves a payload with the [SQL](/docs/sql.md) implementation and reads it back as a stream, against SQL Server LocalDB on the same machine. The database files are sized before each run, so the times don't include file growth. See the [full results](/docs/benchmarks.md#sql-persister).

| Payload | Save | Save and read | Memory allocated, save and read |
|---|---:|---:|---:|
| 1 KB | 2.59 ms | 5.01 ms | 17 KB |
| 100 KB | 3.02 ms | 6.01 ms | 26 KB |
| 1 MB | 12.2 ms | 14.5 ms | 80 KB |
| 10 MB | 39.0 ms | 51.2 ms | 723 KB |

Memory stays well below the payload size, because the data is streamed to and from the `varbinary(max)` column.


## SQL

[Full Docs](/docs/sql.md)


## FileShare

[Full Docs](/docs/fileshare.md)


## Azure Blob Storage

[Full Docs](/docs/azureblob.md)


## Benchmarks

[Full Docs](/docs/benchmarks.md): each persister at different data sizes, and Attachments compared with the claim check.


## Icon

[Gecko](https://thenounproject.com/term/gecko/258949/) designed by [Alex Podolsky](https://thenounproject.com/alphatoster/) from [The Noun Project](https://thenounproject.com/).