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

With the claim check all data items are placed into byte arrays. This means that memory needs to be allocated to store those arrays on either reading or writing. With NServiceBus.Attachments data can be streamed and processed in an async manner. This can significantly decrease the memory pressure on an endpoint.


### Variety of data APIs

With the claim check the only interaction is via byte arrays. NServiceBus.Attachments supports reading and writing using streams, byte arrays, or string.


### Performance

Compared with the file share claim check, `FileShareClaimCheck` in [NServiceBus.ClaimCheck](https://www.nuget.org/packages/NServiceBus.ClaimCheck/). Each run sends a byte array and reads it back. The claim check also serializes the byte array to JSON as base64, so it stores a third more data. The lowest for each payload is in bold. See the [full results](/docs/benchmarks.md#fileshare-nservicebusclaimcheck).

Time:

| Payload | Claim check | Attachments, bytes | Attachments, stream |
|---|---:|---:|---:|
| 1 KB | **0.57 ms** | 1.24 ms | 1.23 ms |
| 100 KB | **0.66 ms** | 1.27 ms | 1.31 ms |
| 1 MB | 2.13 ms | 1.74 ms | **1.63 ms** |
| 10 MB | 15.6 ms | 5.81 ms | **5.35 ms** |

Memory allocated:

| Payload | Claim check | Attachments, bytes | Attachments, stream |
|---|---:|---:|---:|
| 1 KB | **10 KB** | 72 KB | 95 KB |
| 100 KB | 237 KB | 107 KB | **7 KB** |
| 1 MB | 2.3 MB | 1.0 MB | **7 KB** |
| 10 MB | 23.3 MB | 10.0 MB | **7 KB** |

The claim check is faster for payloads up to 100 KB, because it writes one file where Attachments create a directory, a data file and an expiry file. From 1 MB Attachments are faster, about three times faster at 10 MB. From 100 KB, streaming an attachment allocates about 7 KB whatever its size, where the claim check allocates more than twice the payload.


## Compared to the Azure Storage claim check (formerly the DataBus)

The claim check for Azure Blob Storage is `AzureClaimCheck`, in [NServiceBus.DataBus.AzureBlobStorage](https://www.nuget.org/packages/NServiceBus.DataBus.AzureBlobStorage/). Version 7 of that package replaced `AzureDataBus` with `AzureClaimCheck`, but the package kept its DataBus name. The [Azure Blob Storage](/docs/azureblob.md) implementation of Attachments stores to the same service, with the same differences in behavior as [Compared to the claim check](#compared-to-the-claim-check-formerly-the-databus).


### Performance

Each run sends a byte array and reads it back, against [Azurite](https://learn.microsoft.com/azure/storage/common/storage-use-azurite) started with `--inMemoryPersistence` on the same machine. So there is no network or disk on the storage side, and a real storage account adds a round trip to every request. The lowest for each payload is in bold. See the [full results](/docs/benchmarks.md#azure-blob-storage-nservicebusdatabusazureblobstorage).

Time:

| Payload | Claim check | Attachments, bytes | Attachments, stream |
|---|---:|---:|---:|
| 1 KB | 1.68 ms | 1.17 ms | **1.10 ms** |
| 100 KB | 1.79 ms | **1.32 ms** | 1.34 ms |
| 1 MB | 9.15 ms | **3.13 ms** | 5.88 ms |
| 10 MB | 47.6 ms | 39.9 ms | **28.9 ms** |

Memory allocated:

| Payload | Claim check | Attachments, bytes | Attachments, stream |
|---|---:|---:|---:|
| 1 KB | 51 KB | 40 KB | **39 KB** |
| 100 KB | 283 KB | 268 KB | **40 KB** |
| 1 MB | 2.4 MB | 1.0 MB | **46 KB** |
| 10 MB | 23.5 MB | 10.1 MB | **115 KB** |

Attachments are faster at every payload size. Streaming an attachment allocates at most 115 KB, where the claim check allocates more than twice the payload. The claim check also reads the whole blob into a pooled buffer before it deserializes it. The pool reuses those buffers, so they don't show in these numbers, but the whole payload is in memory on every receive.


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