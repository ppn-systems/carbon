// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Config.Documents;
using Carbon.Contracts.Config.Documents.C2S;
using Carbon.Contracts.Config.Documents.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

public sealed class ConfigContractTests
{
    [Fact]
    public void ConfigManifestChangedEvent_RoundTrip_PreservesParallelArrays()
    {
        using ConfigManifestChangedEvent manifest = new()
        {
            ManifestVersion = 12,
            Documents =
            [
                new() { Name = "items", ContentHash = 0xCBF29CE484222325UL, ByteLength = 42, Version = 1 },
                new() { Name = "monsters", ContentHash = ulong.MaxValue, ByteLength = 4 * 1024 * 1024, Version = 7 },
            ],
        };

        using ConfigManifestChangedEvent copy = ConfigManifestChangedEvent.Deserialize(manifest.Serialize());

        Assert.Equal(12u, copy.ManifestVersion);
        Assert.Equal(manifest.Documents, copy.Documents);
    }

    [Fact]
    public void FetchConfigDocuments_RoundTrip_PreservesNames()
    {
        using FetchConfigDocuments request = new() { ManifestVersion = 3, Names = ["loot", "recipes"] };

        using FetchConfigDocuments copy = FetchConfigDocuments.Deserialize(request.Serialize());

        Assert.Equal(3u, copy.ManifestVersion);
        Assert.Equal(["loot", "recipes"], copy.Names);
    }

    [Fact]
    public void FetchConfigDocumentsReply_FullSizeChunk_RoundTripsPayloadAndMetadata()
    {
        byte[] payload = [.. Enumerable.Range(0, ConfigProtocolLimits.ChunkBytes).Select(static i => (byte)(i * 31))];
        using FetchConfigDocumentsReply chunk = new()
        {
            Name = "structures",
            ContentHash = 0x0123456789ABCDEFUL,
            Version = 5,
            TotalLength = 3 * ConfigProtocolLimits.ChunkBytes,
            Offset = ConfigProtocolLimits.ChunkBytes,
            Payload = payload,
        };

        using FetchConfigDocumentsReply copy = FetchConfigDocumentsReply.Deserialize(chunk.Serialize());

        Assert.False(copy.IsTerminator);
        Assert.Equal("structures", copy.Name);
        Assert.Equal(0x0123456789ABCDEFUL, copy.ContentHash);
        Assert.Equal(5u, copy.Version);
        Assert.Equal(3 * ConfigProtocolLimits.ChunkBytes, copy.TotalLength);
        Assert.Equal(ConfigProtocolLimits.ChunkBytes, copy.Offset);
        Assert.Equal(payload, copy.Payload.ToArray());

        using FetchConfigDocumentsReply terminator = new() { IsEndOfStream = true, IsTerminator = true };
        using FetchConfigDocumentsReply terminatorCopy = FetchConfigDocumentsReply.Deserialize(terminator.Serialize());
        Assert.True(terminatorCopy.IsEndOfStream);
        Assert.True(terminatorCopy.IsTerminator);
    }

    [Theory]
    [InlineData("items", true)]
    [InlineData("loot_tables-v2", true)]
    [InlineData("9lives", true)]
    [InlineData("", false)]
    [InlineData("Items", false)]
    [InlineData("_items", false)]
    [InlineData("../items", false)]
    [InlineData("items.json", false)]
    [InlineData(null, false)]
    public void ConfigDocumentName_IsValid_EnforcesRule(string? name, bool expected) =>
        Assert.Equal(expected, ConfigDocumentName.IsValid(name));

    [Fact]
    public void ConfigDocumentName_IsValid_RejectsOverlongName() =>
        Assert.False(ConfigDocumentName.IsValid(new string('a', ConfigProtocolLimits.MaxNameLength + 1)));
}
