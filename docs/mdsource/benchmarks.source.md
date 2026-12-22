# Benchmarks

Benchmark results for the attachment persisters at different data sizes, and for Attachments compared with the NServiceBus [claim check](https://docs.particular.net/nservicebus/messaging/claimcheck/). Results collected using [BenchmarkDotNet](https://benchmarkdotnet.org/).

toc


## Hardware

 * BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26300.10191)
 * 12th Gen Intel Core i5-12600
 * .NET 11.0.1


## Running the benchmarks

```
dotnet run --project src/Attachments.Sql.Benchmarks --configuration Release -- --filter *
dotnet run --project src/Attachments.FileShare.Benchmarks --configuration Release -- --filter *
dotnet run --project src/Attachments.AzureBlob.Benchmarks --configuration Release -- --filter *
```

 * SQL uses [LocalDb](https://github.com/SimonCropp/LocalDb) with a per-iteration isolated database. LocalDb creates each database with a 512 KB log that grows 100 KB at a time, so before each iteration the data and log files are grown to 64 MB. Otherwise saves of 1 MB and more mostly measure file growth.
 * FileShare uses a directory under the temp directory.
 * Azure Blob Storage uses [Azurite](https://learn.microsoft.com/azure/storage/common/storage-use-azurite) on its default blob port, the same as the tests. Set `AzureStorageConnectionString` to use a real account instead.


## Persisters

Each benchmark saves one attachment, and some then read it back:

 * `SaveStream`: saves a non-seekable stream that is written as it is read. The FileShare benchmark saves a `MemoryStream` instead.
 * `SaveBytes`: saves a `MemoryStream` over a byte array.
 * `SaveAndGetBytes`: saves, then reads the attachment into a byte array.
 * `SaveString`: saves a string.
 * `SaveAndGetString`: saves a string, then reads it back as a string.
 * `SaveAndCopyTo`: saves, then copies the attachment to another stream.
 * `SaveAndGetStream`: saves, then opens the attachment as a stream.

In each table, the lowest `Mean` and the lowest `Allocated` for each data size are in bold.


### SQL Persister

| Method | DataSize | Mean | Allocated |
|---|---|---:|---:|
| SaveStream | 1 KB | 2.59 ms | 13.04 KB |
| SaveBytes | 1 KB | **2.35 ms** | **11.50 KB** |
| SaveAndGetBytes | 1 KB | 5.04 ms | 18.52 KB |
| SaveString | 1 KB | 2.40 ms | 18.92 KB |
| SaveAndGetString | 1 KB | 5.08 ms | 31.73 KB |
| SaveAndCopyTo | 1 KB | 4.97 ms | 18.05 KB |
| SaveAndGetStream | 1 KB | 5.01 ms | 16.77 KB |
| SaveStream | 100 KB | **3.02 ms** | 24.41 KB |
| SaveBytes | 100 KB | 3.05 ms | **20.38 KB** |
| SaveAndGetBytes | 100 KB | 5.88 ms | 225.41 KB |
| SaveString | 100 KB | 3.21 ms | 27.74 KB |
| SaveAndGetString | 100 KB | 5.68 ms | 441.10 KB |
| SaveAndCopyTo | 100 KB | 5.99 ms | 32.38 KB |
| SaveAndGetStream | 100 KB | 6.01 ms | 25.65 KB |
| SaveStream | 1 MB | 12.25 ms | 93.32 KB |
| SaveBytes | 1 MB | 12.14 ms | **72.96 KB** |
| SaveAndGetBytes | 1 MB | 13.67 ms | 2,127.09 KB |
| SaveString | 1 MB | **11.82 ms** | 107.76 KB |
| SaveAndGetString | 1 MB | 15.20 ms | 4,239.15 KB |
| SaveAndCopyTo | 1 MB | 12.66 ms | 143.03 KB |
| SaveAndGetStream | 1 MB | 14.46 ms | 79.89 KB |
| SaveStream | 10 MB | 38.99 ms | 871.05 KB |
| SaveBytes | 10 MB | 38.18 ms | **717.54 KB** |
| SaveAndGetBytes | 10 MB | 56.02 ms | 21,204.23 KB |
| SaveString | 10 MB | **37.91 ms** | 966.26 KB |
| SaveAndGetString | 10 MB | 61.96 ms | 42,039.98 KB |
| SaveAndCopyTo | 10 MB | 57.88 ms | 1,368.13 KB |
| SaveAndGetStream | 10 MB | 51.17 ms | 723.36 KB |


### FileShare Persister

| Method | DataSize | Mean | Allocated |
|---|---|---:|---:|
| SaveStream | 1 KB | **0.92 ms** | **3.77 KB** |
| SaveBytes | 1 KB | **0.92 ms** | **3.77 KB** |
| SaveAndGetBytes | 1 KB | 1.03 ms | 6.87 KB |
| SaveString | 1 KB | 1.16 ms | 14.62 KB |
| SaveAndGetString | 1 KB | 1.39 ms | 30.29 KB |
| SaveAndCopyTo | 1 KB | 1.13 ms | 69.62 KB |
| SaveAndGetStream | 1 KB | 1.05 ms | 5.25 KB |
| SaveStream | 100 KB | 0.97 ms | **3.77 KB** |
| SaveBytes | 100 KB | **0.92 ms** | **3.77 KB** |
| SaveAndGetBytes | 100 KB | 1.15 ms | 129.91 KB |
| SaveString | 100 KB | 1.30 ms | 75.92 KB |
| SaveAndGetString | 100 KB | 1.93 ms | 503.33 KB |
| SaveAndCopyTo | 100 KB | 1.15 ms | 5.59 KB |
| SaveAndGetStream | 100 KB | 1.03 ms | 5.25 KB |
| SaveStream | 1 MB | **1.17 ms** | **3.77 KB** |
| SaveBytes | 1 MB | 1.21 ms | **3.77 KB** |
| SaveAndGetBytes | 1 MB | 1.63 ms | 1,029.80 KB |
| SaveString | 1 MB | 1.88 ms | 77.13 KB |
| SaveAndGetString | 1 MB | 6.10 ms | 4,263.78 KB |
| SaveAndCopyTo | 1 MB | 1.64 ms | 5.59 KB |
| SaveAndGetStream | 1 MB | 1.27 ms | 5.25 KB |
| SaveStream | 10 MB | 3.39 ms | **3.77 KB** |
| SaveBytes | 10 MB | **2.98 ms** | **3.77 KB** |
| SaveAndGetBytes | 10 MB | 5.36 ms | 10,245.87 KB |
| SaveString | 10 MB | 7.19 ms | 89.24 KB |
| SaveAndGetString | 10 MB | 42.06 ms | 41,857.87 KB |
| SaveAndCopyTo | 10 MB | 5.87 ms | 5.59 KB |
| SaveAndGetStream | 10 MB | 3.32 ms | 5.25 KB |


### Azure Blob Storage Persister

Azurite runs on the same machine, so there is no network between the endpoint and storage. Against a real storage account each request also pays the network round trip, so expect higher times. The allocations are the client side cost and stay much the same.

These results used Azurite started with `--inMemoryPersistence`, so Azurite's own disk writes aren't included. Azurite's timings varied widely from one process to the next, so each Azure Blob Storage case runs in three processes and the results are averaged. Even so, a few reads at 1 MB and 10 MB varied by 25% to 100% between processes, so treat small differences in those rows with care.

Azurite keeps the data of deleted blobs on disk until its cleanup reclaims it, so a disk-backed Azurite can grow by several GB over a run. Start it with `--inMemoryPersistence` to avoid that:

```
azurite-blob --skipApiVersionCheck --loose --inMemoryPersistence
```

| Method | DataSize | Mean | Allocated |
|---|---|---:|---:|
| SaveStream | 1 KB | 1.36 ms | 44.40 KB |
| SaveBytes | 1 KB | 0.62 ms | **19.89 KB** |
| SaveAndGetBytes | 1 KB | 0.99 ms | 40.05 KB |
| SaveString | 1 KB | **0.61 ms** | 21.56 KB |
| SaveAndGetString | 1 KB | 1.05 ms | 177.95 KB |
| SaveAndCopyTo | 1 KB | 1.05 ms | 40.40 KB |
| SaveAndGetStream | 1 KB | 1.03 ms | 38.69 KB |
| SaveStream | 100 KB | 2.78 ms | 44.77 KB |
| SaveBytes | 100 KB | **0.81 ms** | **19.84 KB** |
| SaveAndGetBytes | 100 KB | 1.33 ms | 139.25 KB |
| SaveString | 100 KB | 0.85 ms | 120.51 KB |
| SaveAndGetString | 100 KB | 1.49 ms | 569.43 KB |
| SaveAndCopyTo | 100 KB | 1.29 ms | 40.70 KB |
| SaveAndGetStream | 100 KB | 1.25 ms | 39.38 KB |
| SaveStream | 1 MB | 11.58 ms | 51.71 KB |
| SaveBytes | 1 MB | **2.43 ms** | 149.05 KB |
| SaveAndGetBytes | 1 MB | 3.67 ms | 1,066.55 KB |
| SaveString | 1 MB | 2.88 ms | 1,173.80 KB |
| SaveAndGetString | 1 MB | 7.31 ms | 5,404.08 KB |
| SaveAndCopyTo | 1 MB | 5.95 ms | 47.84 KB |
| SaveAndGetStream | 1 MB | 3.34 ms | **39.43 KB** |
| SaveStream | 10 MB | 99.50 ms | 118.70 KB |
| SaveBytes | 10 MB | **20.13 ms** | 149.05 KB |
| SaveAndGetBytes | 10 MB | 44.20 ms | 10,296.87 KB |
| SaveString | 10 MB | 23.30 ms | 10,389.72 KB |
| SaveAndGetString | 10 MB | 44.43 ms | 53,500.78 KB |
| SaveAndCopyTo | 10 MB | 27.18 ms | 117.09 KB |
| SaveAndGetStream | 10 MB | 22.21 ms | **51.11 KB** |


## Compared with the claim check

The NServiceBus [claim check](https://docs.particular.net/nservicebus/messaging/claimcheck/), previously called the DataBus, has two implementations:

 * File share, in [NServiceBus.ClaimCheck](https://www.nuget.org/packages/NServiceBus.ClaimCheck/).
 * Azure Blob Storage, in [NServiceBus.DataBus.AzureBlobStorage](https://www.nuget.org/packages/NServiceBus.DataBus.AzureBlobStorage/).

Each benchmark sends a byte array and reads it back:

 * `ClaimCheck` does what the claim check pipeline does for a `ClaimCheckProperty<byte[]>`. On send it serializes the value with `SystemJsonClaimCheckSerializer` into a `MemoryStream`, then calls `Put`. On receive it calls `Get`, then deserializes the stream. The JSON serializer writes a byte array as a base64 string, so the stored data is a third larger.
 * `AttachmentsBytes` saves the bytes as an attachment, then reads them into a byte array.
 * `AttachmentsStream` saves the bytes as an attachment, then reads them as a stream.

None of them send a message. Both approaches send the same message, without the data. `Ratio` and `Alloc Ratio` are relative to `ClaimCheck`, so lower is better, and the lowest for each data size are in bold. See also [Compared to the claim check](/readme.md#compared-to-the-claim-check-formerly-the-databus) for the differences in behavior.


### FileShare (NServiceBus.ClaimCheck)

| Method | DataSize | Mean | Ratio | Allocated | Alloc Ratio |
|---|---|---:|---:|---:|---:|
| ClaimCheck | 1 KB | **0.55 ms** | **1.00** | 10.47 KB | 1.00 |
| AttachmentsBytes | 1 KB | 1.17 ms | 2.11 | 7.90 KB | 0.75 |
| AttachmentsStream | 1 KB | 1.17 ms | 2.13 | **7.02 KB** | **0.67** |
| ClaimCheck | 100 KB | **0.72 ms** | **1.00** | 237.16 KB | 1.00 |
| AttachmentsBytes | 100 KB | 1.13 ms | 1.59 | 106.90 KB | 0.45 |
| AttachmentsStream | 100 KB | 1.22 ms | 1.71 | **7.02 KB** | **0.03** |
| ClaimCheck | 1 MB | 2.08 ms | 1.00 | 2,393.16 KB | 1.000 |
| AttachmentsBytes | 1 MB | 1.62 ms | 0.78 | 1,030.90 KB | 0.431 |
| AttachmentsStream | 1 MB | **1.51 ms** | **0.73** | **7.02 KB** | **0.003** |
| ClaimCheck | 10 MB | 17.92 ms | 1.00 | 23,897.16 KB | 1.000 |
| AttachmentsBytes | 10 MB | 5.53 ms | 0.31 | 10,246.90 KB | 0.429 |
| AttachmentsStream | 10 MB | **5.23 ms** | **0.29** | **7.02 KB** | **0.000** |


### Azure Blob Storage (NServiceBus.DataBus.AzureBlobStorage)

The Azure Blob Storage claim check reads the whole blob into a pooled `RecyclableMemoryStream` before it deserializes it. The pooled buffers are reused between reads, so they don't show in `Allocated`, but the whole payload is in memory on every receive.

| Method | DataSize | Mean | Ratio | Allocated | Alloc Ratio |
|---|---|---:|---:|---:|---:|
| ClaimCheck | 1 KB | 1.68 ms | 1.00 | 51.05 KB | 1.00 |
| AttachmentsBytes | 1 KB | 1.17 ms | 0.70 | 39.93 KB | 0.78 |
| AttachmentsStream | 1 KB | **1.10 ms** | **0.66** | **38.88 KB** | **0.76** |
| ClaimCheck | 100 KB | 1.79 ms | 1.00 | 282.59 KB | 1.00 |
| AttachmentsBytes | 100 KB | **1.32 ms** | **0.74** | 268.46 KB | 0.95 |
| AttachmentsStream | 100 KB | 1.34 ms | 0.75 | **40.09 KB** | **0.14** |
| ClaimCheck | 1 MB | 9.15 ms | 1.00 | 2,449.73 KB | 1.00 |
| AttachmentsBytes | 1 MB | **3.13 ms** | **0.42** | 1,067.11 KB | 0.44 |
| AttachmentsStream | 1 MB | 5.88 ms | 0.80 | **46.18 KB** | **0.02** |
| ClaimCheck | 10 MB | 47.61 ms | 1.00 | 24,050.24 KB | 1.000 |
| AttachmentsBytes | 10 MB | 39.89 ms | 0.85 | 10,301.95 KB | 0.428 |
| AttachmentsStream | 10 MB | **28.91 ms** | **0.62** | **115.20 KB** | **0.005** |


### SQL Server

NServiceBus has no SQL Server claim check. The [SQL Server transport](https://docs.particular.net/transports/sql/) has no message size limit, so the alternative is to put the data in the message body. The data is then stored with the message in the queue table, and it is in memory in full when the message is sent and received. This is a transport operation rather than a storage one, so it isn't benchmarked here.


## Key Insights

 * **FileShare is the fastest persister**: saving 10 MB takes about 3 ms on FileShare, 20 ms on Azure Blob Storage (in-memory Azurite on the same machine) and 38 ms on SQL (LocalDb on the same machine).
 * **Streaming reads keep memory flat**: at 10 MB, `SaveAndGetStream` allocates about 723 KB (SQL), 5 KB (FileShare) and 51 KB (Azure Blob Storage). `SaveAndGetBytes` allocates about 21 MB, 10 MB and 10 MB, because the data is copied into a byte array.
 * **`SaveStream` keeps memory bounded**: at 10 MB, saving a non-seekable stream allocates about 871 KB on SQL and 119 KB on Azure Blob Storage, because the data is written as it is read. On Azure Blob Storage it takes longer than saving a seekable stream (100 ms compared with 20 ms).
 * **String round trips are expensive**: `SaveAndGetString` at 10 MB allocates about 41 MB (SQL and FileShare) and 52 MB (Azure Blob Storage), from encoding and decoding.
 * **The claim check holds the whole payload in memory, twice**: it allocates about 2.3 times the payload (23 MB at 10 MB), for the serialized base64 JSON on send and the deserialized array on receive. `AttachmentsStream` allocates 7 KB on FileShare at every size, and at most 115 KB on Azure Blob Storage.
 * **Small payloads are faster with the FileShare claim check**: it takes about half the time of Attachments at 1 KB, and 60% at 100 KB, because it writes one file, where Attachments creates a directory, the data file and an expiry file. From 1 MB Attachments is faster, and about three times faster at 10 MB.
 * **Attachments are faster than the Azure Blob Storage claim check at every size**: at 10 MB they take 29 to 40 ms compared with 48 ms.
