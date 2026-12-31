// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Carbon.Configuration;
using Carbon.Configuration.Modding.Assets;
using Carbon.Contracts.Config.ModAssets;
using Carbon.Contracts.Config.ModAssets.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Networking.Configuration;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class SessionModAssetSyncTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"carbon-desktop-asset-sync-{Guid.NewGuid():N}");

    [Fact]
    public async System.Threading.Tasks.Task SessionModAssetSync_ComposesServerUnderLocal_AndCleansSessionOnDisconnect()
    {
        string serverCache = Path.Combine(_root, "server-cache");
        string localModsDir = Path.Combine(_root, "local-mods");
        string localMod = Path.Combine(localModsDir, "local_pack");
        Directory.CreateDirectory(Path.Combine(localMod, "assets", "localization"));
        await File.WriteAllTextAsync(Path.Combine(localMod, "mod.json"), """{"id":"local_pack","name":"Local Pack","version":"1.0.0"}""");
        await File.WriteAllTextAsync(Path.Combine(localMod, "assets", "localization", "en.ini"), "[mod]\nkey=local\n");

        byte[] serverLocBytes = Encoding.UTF8.GetBytes("[mod]\nkey=server\n");
        ulong hash = ConfigContentHash.Compute(serverLocBytes);

        SessionModAssetSync sync = new(serverCache, (version, paths) => StreamSingleAsync(paths, serverLocBytes, hash));
        using ModAssetManifestChangedEvent manifest = new()
        {
            ManifestVersion = 1,
            Mods = [new ModWire { Id = "server_pack", Name = "Server Pack", Version = "1.0.0" }],
            Files = [new ModAssetFileWire { Path = "server_pack/localization/en.ini", ContentHash = hash, ByteLength = serverLocBytes.Length }],
        };

        sync.OnAssetManifest(manifest);
        SyncedServerModAssets synced = await sync.WaitForAssetsAsync(System.Threading.CancellationToken.None).ConfigureAwait(true);

        synced.SessionDirectory.Should().NotBeNullOrEmpty();
        Directory.Exists(synced.SessionDirectory!).Should().BeTrue();
        string sessionDir = synced.SessionDirectory!;

        ModAssetRoots localRoots = ModAssetRoots.Discover(localModsDir);
        ModAssetRoots composed = ModAssetRoots.Compose(synced, localRoots);

        composed.ServerMods.Should().ContainSingle(m => m.Id == "server_pack");
        composed.Mods.Should().ContainSingle(m => m.Manifest.Id == "local_pack");
        // Server localization loads before local pack so local packs override server strings.
        composed.Localization.Should().HaveCount(2);
        composed.Localization[0].Should().StartWith(sessionDir);
        composed.Localization[1].Should().Contain("local_pack");

        sync.ClearSessionAssets();
        Directory.Exists(sessionDir).Should().BeFalse();
        sync.Current.ServerMods.Should().BeEmpty();
    }

    [Fact]
    public void GameAudio_ReloadOverlays_ReplacesEngineSafelyWhenModAudioChanges()
    {
        string audioRoot = Path.Combine(_root, "base-audio");
        string modAudio = Path.Combine(_root, "mod-audio");
        Directory.CreateDirectory(audioRoot);
        Directory.CreateDirectory(modAudio);
        File.WriteAllText(Path.Combine(audioRoot, "audio.json"), """{"cues":[]}""");
        File.WriteAllText(Path.Combine(modAudio, "audio.json"), """{"cues":[{"id":"ui.custom","files":[],"bus":"ui"}]}""");

        AudioSettings settings = new();
        using GameAudio audio = GameAudio.Create(audioRoot, settings);
        audio.Engine.Catalog.Count.Should().Be(0);

        audio.ReloadOverlays([modAudio], settings);
        audio.Engine.Catalog.Count.Should().Be(1);

        // Null-audio backend runs cleanly with zero exceptions on identical reload or revert to empty.
        audio.ReloadOverlays([], settings);
        audio.Engine.Catalog.Count.Should().Be(0);
    }

    private static async IAsyncEnumerable<FetchModAssetsReply> StreamSingleAsync(string[] paths, byte[] payload, ulong hash)
    {
        await System.Threading.Tasks.Task.Yield();
        yield return new FetchModAssetsReply
        {
            IsEndOfStream = true,
            Path = paths[0],
            ContentHash = hash,
            TotalLength = payload.Length,
            Offset = 0,
            Payload = payload,
        };
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
