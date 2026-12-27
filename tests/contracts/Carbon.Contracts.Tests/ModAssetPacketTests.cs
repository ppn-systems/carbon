// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Config.Documents;
using Carbon.Contracts.Config.ModAssets;
using Carbon.Contracts.Config.ModAssets.C2S;
using Carbon.Contracts.Config.ModAssets.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

public sealed class ModAssetPacketTests
{
    [Fact]
    public void WireProtocol_Version_IsAtLeastOne() =>
        Assert.True(WireProtocol.Version >= 1);

    [Fact]
    public void ModAssetManifestChangedEvent_RoundTrip_PreservesModListAndAssets()
    {
        using ModAssetManifestChangedEvent manifest = new()
        {
            ManifestVersion = 4,
            ModIds = ["crimson_relics"],
            ModNames = ["Crimson Relics"],
            ModVersions = ["1.2.0"],
            Paths = ["crimson_relics/art/items/blade.cvg.json", "crimson_relics/localization/en.ini"],
            ContentHashes = [0x1122334455667788UL, 0xAABBCCDDEEFF0011UL],
            ByteLengths = [512, 128],
        };

        using ModAssetManifestChangedEvent copy = ModAssetManifestChangedEvent.Deserialize(manifest.Serialize());

        Assert.Equal(4u, copy.ManifestVersion);
        Assert.Equal(manifest.ModIds, copy.ModIds);
        Assert.Equal(manifest.ModNames, copy.ModNames);
        Assert.Equal(manifest.ModVersions, copy.ModVersions);
        Assert.Equal(manifest.Paths, copy.Paths);
        Assert.Equal(manifest.ContentHashes, copy.ContentHashes);
        Assert.Equal(manifest.ByteLengths, copy.ByteLengths);
    }

    [Fact]
    public void FetchModAssets_RoundTrip_PreservesVersionAndPaths()
    {
        using FetchModAssets req = new()
        {
            ManifestVersion = 7,
            Paths = ["crimson_relics/audio/sfx/hit.ogg"],
        };

        using FetchModAssets copy = FetchModAssets.Deserialize(req.Serialize());

        Assert.Equal(7u, copy.ManifestVersion);
        Assert.Equal(["crimson_relics/audio/sfx/hit.ogg"], copy.Paths);
    }

    [Fact]
    public void FetchModAssetsReply_FullChunkAndTerminator_RoundTrip()
    {
        byte[] payload = [.. Enumerable.Range(0, ConfigProtocolLimits.ChunkBytes).Select(static i => (byte)(i * 13))];
        using FetchModAssetsReply chunk = new()
        {
            Path = "crimson_relics/vfx/sheets/slash.png",
            ContentHash = 0xDEADBEEFCAFEBABEUL,
            TotalLength = ConfigProtocolLimits.ChunkBytes * 2,
            Offset = ConfigProtocolLimits.ChunkBytes,
            Payload = payload,
        };

        using FetchModAssetsReply copy = FetchModAssetsReply.Deserialize(chunk.Serialize());

        Assert.False(copy.IsTerminator);
        Assert.Equal("crimson_relics/vfx/sheets/slash.png", copy.Path);
        Assert.Equal(0xDEADBEEFCAFEBABEUL, copy.ContentHash);
        Assert.Equal(ConfigProtocolLimits.ChunkBytes * 2, copy.TotalLength);
        Assert.Equal(ConfigProtocolLimits.ChunkBytes, copy.Offset);
        Assert.Equal(payload, copy.Payload.ToArray());

        using FetchModAssetsReply terminator = new() { IsEndOfStream = true, IsTerminator = true };
        using FetchModAssetsReply termCopy = FetchModAssetsReply.Deserialize(terminator.Serialize());
        Assert.True(termCopy.IsEndOfStream);
        Assert.True(termCopy.IsTerminator);
    }

    [Theory]
    [InlineData("crimson_relics/art/catalog.cvg.json", true)]
    [InlineData("crimson_relics/art/items/crimson_fang_blade.cvg.json", true)]
    [InlineData("crimson_relics/audio/audio.json", true)]
    [InlineData("crimson_relics/audio/sfx/hit.ogg", true)]
    [InlineData("crimson_relics/vfx/vfx.json", true)]
    [InlineData("crimson_relics/vfx/sheets/flare.png", true)]
    [InlineData("crimson_relics/localization/en.ini", true)]
    [InlineData("crimson_relics/localization/sub/en.ini", false)]
    [InlineData("crimson_relics/art/bad.png", false)]
    [InlineData("crimson_relics/scripts/relics.script.json", false)]
    [InlineData("crimson_relics/config/items.json", false)]
    [InlineData("../escape/art/a.json", false)]
    [InlineData("crimson_relics/art/../../evil.json", false)]
    [InlineData("crimson_relics\\art\\catalog.cvg.json", false)]
    [InlineData("/crimson_relics/art/catalog.cvg.json", false)]
    [InlineData("a/art/catalog.cvg.json", false)]
    [InlineData("BadCap/art/catalog.cvg.json", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void ModAssetPath_IsValid_EnforcesSandboxRules(string? path, bool expected) =>
        Assert.Equal(expected, ModAssetPath.IsValid(path));
}
