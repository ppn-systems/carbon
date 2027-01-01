// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Modding;
using Carbon.Configuration.Modding.Assets;
using Carbon.Contracts.Config.Documents;
using Carbon.Contracts.Config.ModAssets.C2S;
using Carbon.Contracts.Config.ModAssets.S2C;
using Carbon.Runtime.Configuration;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests.Configuration;

public sealed class ModAssetStoreTests : IDisposable
{
    private readonly TempConfigDirectory _configDir = new();
    private readonly string _modsRoot = Path.Combine(Path.GetTempPath(), "carbon-mod-asset-store-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task GameConfigStore_StreamsModAssetsAndSyncsClientCacheEndToEnd()
    {
        _configDir.Write("items.json", """{"version":1,"items":[]}""");
        string modDir = Path.Combine(_modsRoot, "amber_pack");
        Directory.CreateDirectory(Path.Combine(modDir, "assets", "art", "items"));
        Directory.CreateDirectory(Path.Combine(modDir, "assets", "localization"));
        await File.WriteAllTextAsync(Path.Combine(modDir, "mod.json"), """{"id":"amber_pack","name":"Amber Pack","version":"1.2.0"}""");

        byte[] artPayload = new byte[ConfigProtocolLimits.ChunkBytes + 500];
        Array.Fill(artPayload, (byte)'A');
        artPayload[0] = (byte)'{';
        artPayload[^1] = (byte)'}';
        await File.WriteAllBytesAsync(Path.Combine(modDir, "assets", "art", "items", "amber_blade.cvg.json"), artPayload);
        byte[] locPayload = Encoding.UTF8.GetBytes("[items]\namber_blade=Amber Blade\n");
        await File.WriteAllBytesAsync(Path.Combine(modDir, "assets", "localization", "en.ini"), locPayload);

        GameConfigStore store = GameConfigStore.Load(_configDir.Path, modsDirectory: _modsRoot);
        using ModAssetManifestChangedEvent manifest = store.CreateAssetManifest();

        manifest.ManifestVersion.Should().Be(1u);
        manifest.Mods.Select(static m => m.Id).Should().Equal("amber_pack");
        manifest.Mods.Select(static m => m.Name).Should().Equal("Amber Pack");
        manifest.Mods.Select(static m => m.Version).Should().Equal("1.2.0");
        manifest.Files.Select(static f => f.Path).Should().Contain("amber_pack/art/items/amber_blade.cvg.json");
        manifest.Files.Select(static f => f.Path).Should().Contain("amber_pack/localization/en.ini");

        string clientCacheRoot = Path.Combine(_modsRoot, "client-cache");
        ModAssetBlobCache blobCache = new(clientCacheRoot);
        ModAssetSyncClient syncClient = new(blobCache);
        SyncedServerModAssets? synced = null;
        syncClient.Ready += assets => synced = assets;

        string[] requested = syncClient.HandleManifest(manifest);
        requested.Should().HaveCount(2);

        List<byte[]> receivedChunks = [];
        using FetchModAssets req = new() { ManifestVersion = manifest.ManifestVersion, Paths = requested };
        ConfigRequestStatus status = await store.HandleFetchModAssetsAsync(req, (chunk, _) =>
        {
            receivedChunks.Add(chunk.Serialize());
            return ValueTask.CompletedTask;
        });

        status.Should().Be(ConfigRequestStatus.Ok);
        foreach (byte[] serialized in receivedChunks)
        {
            using FetchModAssetsReply copy = FetchModAssetsReply.Deserialize(serialized);
            _ = syncClient.HandleChunk(copy);
        }

        synced.Should().NotBeNull();
        try
        {
            synced!.ServerMods.Should().ContainSingle(m => m.Id == "amber_pack" && m.Version == "1.2.0");
            (await File.ReadAllBytesAsync(Path.Combine(synced.ArtDirectories[0], "items", "amber_blade.cvg.json"))).Should().Equal(artPayload);
            (await File.ReadAllBytesAsync(Path.Combine(synced.LocalizationDirectories[0], "en.ini"))).Should().Equal(locPayload);
        }
        finally
        {
            synced?.CleanupSessionFiles();
        }
    }

    [Fact]
    public async Task Reload_DetectsEditedAssetBytes_AndStaleRequestsReturnStaleManifest()
    {
        _configDir.Write("items.json", """{"version":1,"items":[]}""");
        string modDir = Path.Combine(_modsRoot, "sfx_pack");
        Directory.CreateDirectory(Path.Combine(modDir, "assets", "localization"));
        await File.WriteAllTextAsync(Path.Combine(modDir, "mod.json"), """{"id":"sfx_pack","name":"SFX Pack","version":"1.0.0"}""");
        string locPath = Path.Combine(modDir, "assets", "localization", "en.ini");
        await File.WriteAllTextAsync(locPath, "[items]\nkey=one\n");

        GameConfigStore store = GameConfigStore.Load(_configDir.Path, modsDirectory: _modsRoot);
        List<ServerModAssetReloadOutcome> events = [];
        store.AssetManifestChanged += events.Add;

        await File.WriteAllTextAsync(locPath, "[items]\nkey=two\n");
        ConfigManifestChange configReload = store.Reload().Change;

        configReload.HasChanges.Should().BeFalse();
        events.Should().ContainSingle();
        events[0].ManifestVersion.Should().Be(2u);
        events[0].AssetCount.Should().Be(1);

        using FetchModAssets staleReq = new()
        {
            ManifestVersion = 1u,
            Paths = ["sfx_pack/localization/en.ini"],
        };
        ConfigRequestStatus status = await store.HandleFetchModAssetsAsync(staleReq, (_, _) => ValueTask.CompletedTask);
        status.Should().Be(ConfigRequestStatus.StaleManifest);
    }

    public void Dispose()
    {
        _configDir.Dispose();
        if (Directory.Exists(_modsRoot))
        {
            Directory.Delete(_modsRoot, recursive: true);
        }
    }
}
