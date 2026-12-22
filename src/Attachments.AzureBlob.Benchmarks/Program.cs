var config = DefaultConfig.Instance
    .WithArtifactsPath("BenchmarkDotNet.Artifacts.AzureBlob");
BenchmarkSwitcher.FromAssembly(typeof(PersisterBenchmarks).Assembly).Run(args, config);
