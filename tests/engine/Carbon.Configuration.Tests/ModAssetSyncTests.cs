// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Carbon.Configuration.Modding.Assets;
using Carbon.Configuration.Sync;
using Carbon.Contracts.Config.ModAssets;
using Carbon.Contracts.Config.ModAssets.S2C;
using FluentAssertions;
using Xunit;

namespace Carbon.Configuration.Tests;

public sealed class ModAssetSyncTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"carbon-asset-sync-{Guid.NewGuid():N}");

    [Fact]
    public void ModAssetSyncClient_ShouldDownloadVerifyCacheAndMaterializeOrderedDirectories()
    {
        ModAssetBlobCache cache = new(_root);
        ModAssetSyncClient client = new(cache);
        SyncedServerModAssets? completed = null;
        string? fault = null;
        client.Ready += assets => completed = assets;
        client.Faulted += reason => fault = reason;

        byte[] artBytes = Encoding.UTF8.GetBytes("{\"id\":9101}");
        byte[] locBytes = Encoding.UTF8.GetBytes("[items]\nblade=Crimson Blade\n");
        using ModAssetManifestChangedEvent manifest = new()
        {
            ManifestVersion = 2,
            Mods =
            [
                new ModWire { Id = "base_pack", Name = "Base Pack", Version = "1.0.0" },
                new ModWire { Id = "top_pack", Name = "Top Pack", Version = "2.0.0" },
            ],
            Files =
            [
                new ModAssetFileWire { Path = "top_pack/art/items/blade.cvg.json", ContentHash = ConfigContentHash.Compute(artBytes), ByteLength = artBytes.Length },
                new ModAssetFileWire { Path = "base_pack/localization/en.ini", ContentHash = ConfigContentHash.Compute(locBytes), ByteLength = locBytes.Length },
            ],
        };

        string[] toRequest = client.HandleManifest(manifest);
        toRequest.Should().BeEquivalentTo(["top_pack/art/items/blade.cvg.json", "base_pack/localization/en.ini"]);
        client.State.Should().Be(ConfigSyncState.Downloading);

        using FetchModAssetsReply chunk1 = new()
        {
            Path = "top_pack/art/items/blade.cvg.json",
            ContentHash = ConfigContentHash.Compute(artBytes),
            TotalLength = artBytes.Length,
            Offset = 0,
            Payload = artBytes,
        };
        client.HandleChunk(chunk1).Should().BeEmpty();

        using FetchModAssetsReply chunk2 = new()
        {
            IsEndOfStream = true,
            Path = "base_pack/localization/en.ini",
            ContentHash = ConfigContentHash.Compute(locBytes),
            TotalLength = locBytes.Length,
            Offset = 0,
            Payload = locBytes,
        };
        client.HandleChunk(chunk2).Should().BeEmpty();

        fault.Should().BeNull();
        client.State.Should().Be(ConfigSyncState.Ready);
        completed.Should().NotBeNull();
        try
        {
            completed!.ServerMods.Should().HaveCount(2);
            completed.ArtDirectories.Should().ContainSingle();
            completed.LocalizationDirectories.Should().ContainSingle();
            File.ReadAllBytes(Path.Combine(completed.ArtDirectories[0], "items", "blade.cvg.json")).Should().Equal(artBytes);
            File.ReadAllBytes(Path.Combine(completed.LocalizationDirectories[0], "en.ini")).Should().Equal(locBytes);
        }
        finally
        {
            completed?.CleanupSessionFiles();
        }

        // Second sync with the exact same hashes uses the verified disk blob cache without requesting chunks.
        ModAssetSyncClient secondClient = new(cache);
        SyncedServerModAssets? cachedCompleted = null;
        secondClient.Ready += assets => cachedCompleted = assets;
        secondClient.HandleManifest(manifest).Should().BeEmpty();
        secondClient.State.Should().Be(ConfigSyncState.Ready);
        cachedCompleted.Should().NotBeNull();
        try
        {
            cachedCompleted!.ArtDirectories.Should().ContainSingle();
        }
        finally
        {
            cachedCompleted?.CleanupSessionFiles();
        }
    }

    [Fact]
    public void ModAssetSyncClient_ShouldFaultOnCorruptedChunksOrPathTraversalManifest()
    {
        ModAssetBlobCache cache = new(_root);
        ModAssetSyncClient badManifestClient = new(cache);
        string? badReason = null;
        badManifestClient.Faulted += r => badReason = r;

        using ModAssetManifestChangedEvent unsafeManifest = new()
        {
            ManifestVersion = 1,
            Mods =
            [
                new ModWire { Id = "evil_mod", Name = "Evil", Version = "1.0.0" },
            ],
            Files =
            [
                new ModAssetFileWire { Path = "evil_mod/art/../../evil.json", ContentHash = 123UL, ByteLength = 4 },
            ],
        };
        badManifestClient.HandleManifest(unsafeManifest).Should().BeEmpty();
        badManifestClient.State.Should().Be(ConfigSyncState.Faulted);
        badReason.Should().NotBeNullOrEmpty();

        ModAssetSyncClient retryClient = new(cache, maxAttemptsPerAsset: 2);
        string? retryFault = null;
        retryClient.Faulted += r => retryFault = r;
        byte[] expected = Encoding.UTF8.GetBytes("{\"ok\":true}");
        using ModAssetManifestChangedEvent validManifest = new()
        {
            ManifestVersion = 1,
            Mods =
            [
                new ModWire { Id = "good_mod", Name = "Good", Version = "1.0.0" },
            ],
            Files =
            [
                new ModAssetFileWire { Path = "good_mod/art/a.json", ContentHash = ConfigContentHash.Compute(expected), ByteLength = expected.Length },
            ],
        };
        retryClient.HandleManifest(validManifest).Should().Equal("good_mod/art/a.json");

        byte[] tampered = Encoding.UTF8.GetBytes("{\"ok\":nope}");
        using FetchModAssetsReply badChunk = new()
        {
            IsEndOfStream = true,
            Path = "good_mod/art/a.json",
            ContentHash = ConfigContentHash.Compute(expected),
            TotalLength = expected.Length,
            Offset = 0,
            Payload = tampered,
        };
        retryClient.HandleChunk(badChunk).Should().Equal("good_mod/art/a.json");
        retryClient.HandleChunk(badChunk).Should().BeEmpty();
        retryClient.State.Should().Be(ConfigSyncState.Faulted);
        retryFault.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void ModAssetSyncClient_ShouldEmitSyncProgressAndResetOnCompletion()
    {
        ModAssetBlobCache cache = new(_root);
        ModAssetSyncClient client = new(cache);
        List<ModAssetSyncProgress> snapshots = [];
        client.ProgressChanged += snapshots.Add;

        byte[] payloadA = Encoding.UTF8.GetBytes("{\"item\":1234}");
        byte[] payloadB = Encoding.UTF8.GetBytes("lang=en");
        using ModAssetManifestChangedEvent manifest = new()
        {
            ManifestVersion = 2,
            Mods =
            [
                new ModWire { Id = "sync_mod", Name = "Sync Mod", Version = "1.0.0" },
            ],
            Files =
            [
                new ModAssetFileWire { Path = "sync_mod/art/a.json", ContentHash = ConfigContentHash.Compute(payloadA), ByteLength = payloadA.Length },
                new ModAssetFileWire { Path = "sync_mod/localization/en.ini", ContentHash = ConfigContentHash.Compute(payloadB), ByteLength = payloadB.Length },
            ],
        };

        client.HandleManifest(manifest).Should().Equal("sync_mod/art/a.json", "sync_mod/localization/en.ini");
        client.Progress.IsSyncing.Should().BeTrue();
        client.Progress.TotalFiles.Should().Be(2);
        client.Progress.CompletedFiles.Should().Be(0);

        int split = 6;
        using FetchModAssetsReply part1 = new()
        {
            Path = "sync_mod/art/a.json",
            ContentHash = ConfigContentHash.Compute(payloadA),
            TotalLength = payloadA.Length,
            Offset = 0,
            Payload = payloadA.AsMemory(0, split),
        };
        client.HandleChunk(part1);
        client.Progress.IsSyncing.Should().BeTrue();
        client.Progress.CompletedFiles.Should().Be(0);
        client.Progress.DownloadedBytes.Should().Be(split);
        client.Progress.Fraction.Should().BeGreaterThan(0f);

        using FetchModAssetsReply part2 = new()
        {
            Path = "sync_mod/art/a.json",
            ContentHash = ConfigContentHash.Compute(payloadA),
            TotalLength = payloadA.Length,
            Offset = split,
            Payload = payloadA.AsMemory(split),
        };
        client.HandleChunk(part2);
        client.Progress.CompletedFiles.Should().Be(1);

        using FetchModAssetsReply fileB = new()
        {
            IsEndOfStream = true,
            Path = "sync_mod/localization/en.ini",
            ContentHash = ConfigContentHash.Compute(payloadB),
            TotalLength = payloadB.Length,
            Offset = 0,
            Payload = payloadB,
        };
        client.HandleChunk(fileB);
        client.State.Should().Be(ConfigSyncState.Ready);
        client.Progress.Should().Be(ModAssetSyncProgress.Idle);
        snapshots.Should().NotBeEmpty();
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
