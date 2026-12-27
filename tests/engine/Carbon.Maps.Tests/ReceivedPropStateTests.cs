// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Data;
using Carbon.Maps.Networking;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// A chunk packet says what is left of a prop. What the prop is, its full durability and the tool tier it asks, comes
/// from the seed and the catalog on the client as on the server.
/// </summary>
public sealed class ReceivedPropStateTests
{
    private const float TileSize = 32f;

    private static readonly MapPropKind[] s_destructible =
        [.. Enum.GetValues<MapPropKind>().Where(static kind => MapProp.BaselineDestructibility(kind).IsDestructible)];

    [Theory]
    [InlineData(1f)]
    [InlineData(float.MaxValue)]
    public void ApplyTo_ReceivedDelta_KeepsTheMaximumAndTierOfEveryProp(float damage)
    {
        ChunkDelta server = new(0, 0);
        for (int i = 0; i < s_destructible.Length; i++)
        {
            server.Props.SetPropState(i % Chunk2D.Size, i / Chunk2D.Size, MapProp.BaselineDestructibility(s_destructible[i]).ApplyDamage(damage), 0UL, default);
        }

        Chunk2D client = SeededChunk();
        Receive(server).ApplyTo(client, TileSize);

        for (int i = 0; i < s_destructible.Length; i++)
        {
            PropDestructibility seed = MapProp.BaselineDestructibility(s_destructible[i]);
            PropDestructibility seen = client.Props[client.Props.FindIndexAt(i % Chunk2D.Size, i / Chunk2D.Size)].Destructibility;
            seen.Should().Be(seed.ApplyDamage(damage), $"{s_destructible[i]} is what the seed made, with what the server left of it");
        }
    }

    [Fact]
    public void ApplyTo_ReceivedStump_NeedsNoTool()
    {
        ChunkDelta server = new(0, 0);
        int oak = Array.IndexOf(s_destructible, MapPropKind.OakTree);
        server.Props.SetPropState(oak % Chunk2D.Size, oak / Chunk2D.Size, PropDestructibility.Create(40f, 0), 0UL, new TreeGrowth(TreeGrowthStage.Stump, MapPropKind.OakTree));

        Chunk2D client = SeededChunk();
        Receive(server).ApplyTo(client, TileSize);

        MapProp stump = client.Props[client.Props.FindIndexAt(oak % Chunk2D.Size, oak / Chunk2D.Size)];
        stump.GrowthStage.Should().Be(TreeGrowthStage.Stump);
        stump.Destructibility.Should().Be(PropDestructibility.Create(40f, 0));
    }

    private static Chunk2D SeededChunk()
    {
        Chunk2D chunk = new(0, 0);
        for (int i = 0; i < s_destructible.Length; i++)
        {
            MapPropKind kind = s_destructible[i];
            chunk.Props.Add(MapProp.Create(
                kind, MapProp.CategoryOf(kind), MapProp.BaselineDestructibility(kind), i % Chunk2D.Size, i / Chunk2D.Size, i * TileSize, 0f, 8f, 8f, 0f, 0f, true, 0U, 0U));
        }

        return chunk;
    }

    private static ChunkDelta Receive(ChunkDelta server)
    {
        using FetchMapChunkReply packet = SentChunk.Of(server);
        using FetchMapChunkReply received = FetchMapChunkReply.Deserialize(packet.Serialize());
        return ChunkDeltaPacketMapper.FromPacket(received, TestStructures.Shipped);
    }
}
