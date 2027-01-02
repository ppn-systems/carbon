// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Primitives.Hashing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// Golden fingerprints of whole cavern pockets: every tile, the great hall with the tiles of its boss and its chest, and every
/// prop, for several seeds and entrances.
/// </summary>
public sealed class CavernFingerprintTests
{
    private const float TileSize = 32f;

    [Theory]
    [InlineData(1337UL, 0, 12996848064720034994UL)]
    [InlineData(1337UL, 1, 7404251348575819097UL)]
    [InlineData(4242UL, 0, 16693761000225575415UL)]
    [InlineData(4242UL, 1, 2415551294700286044UL)]
    [InlineData(987654321UL, 0, 2722988358811473905UL)]
    [InlineData(987654321UL, 1, 12739875949036121763UL)]
    public void Pocket_SeedAndEntrance_MatchesTheGoldenFingerprint(ulong seed, int entrance, ulong golden)
    {
        CavernWorldGenerator generator = new(seed);
        CaveEntranceSite site = FindActiveSite(generator.Caves, entrance);

        CavernPocketPlan plan = CavernPocketPlan.Build(seed, in site, TileSize, MineCatalog.Shipped);

        plan.HasGrandHall.Should().BeTrue("the fingerprint must cover a great hall");
        ulong hash = HashSites(Fnv1a64.OffsetBasis, plan);
        hash = HashTiles(hash, plan, in site);
        hash = HashProps(hash, plan, in site, out int props);
        props.Should().BeGreaterThan(0, "a fingerprint without props proves little");
        hash.Should().Be(golden);
    }

    private static CaveEntranceSite FindActiveSite(CaveEntranceResolver resolver, int index)
    {
        for (int cy = -5; cy <= 5; cy++)
        {
            for (int cx = -5; cx <= 5; cx++)
            {
                CaveEntranceSite site = resolver.GetCell(cx, cy);
                if (site.Exists && index-- == 0)
                {
                    return site;
                }
            }
        }

        throw new InvalidOperationException("The seed has too few cave entrances.");
    }

    private static ulong HashSites(ulong hash, CavernPocketPlan plan)
    {
        hash = Append(hash, plan.HasGrandHall ? 1 : 0);
        hash = Append(hash, plan.GrandHallBossTile.TileX);
        hash = Append(hash, plan.GrandHallBossTile.TileY);
        hash = Append(hash, plan.GrandHallChestTile.TileX);
        return Append(hash, plan.GrandHallChestTile.TileY);
    }

    private static ulong HashTiles(ulong hash, CavernPocketPlan plan, in CaveEntranceSite site)
    {
        for (int y = 0; y < CavernPocketPlan.GridSize; y++)
        {
            for (int x = 0; x < CavernPocketPlan.GridSize; x++)
            {
                int wx = site.TileX + x - CavernPocketPlan.HalfExtent;
                int wy = site.TileY + y - CavernPocketPlan.HalfExtent;
                plan.TrySampleTile(wx, wy, out MapTile tile).Should().BeTrue();
                hash = Append(hash, tile.IsSolid ? 1 : 0);
                hash = Append(hash, tile.HeightLevel);
                hash = Append(hash, tile.Variant);
                hash = Append(hash, BitConverter.SingleToInt32Bits(tile.Moisture));
                hash = Append(hash, BitConverter.SingleToInt32Bits(tile.Elevation));
            }
        }

        return hash;
    }

    private static ulong HashProps(ulong hash, CavernPocketPlan plan, in CaveEntranceSite site, out int count)
    {
        count = 0;
        int minX = Chunk2D.ToChunkCoord(site.TileX - CavernPocketPlan.HalfExtent);
        int maxX = Chunk2D.ToChunkCoord(site.TileX + CavernPocketPlan.HalfExtent - 1);
        int minY = Chunk2D.ToChunkCoord(site.TileY - CavernPocketPlan.HalfExtent);
        int maxY = Chunk2D.ToChunkCoord(site.TileY + CavernPocketPlan.HalfExtent - 1);
        for (int cy = minY; cy <= maxY; cy++)
        {
            for (int cx = minX; cx <= maxX; cx++)
            {
                Chunk2D chunk = new(cx, cy);
                plan.CopyPropsForChunk(chunk, cx, cy);
                count += chunk.Props.Count;
                for (int i = 0; i < chunk.Props.Count; i++)
                {
                    hash = HashProp(hash, chunk.Props[i]);
                }
            }
        }

        return hash;
    }

    private static ulong HashProp(ulong hash, in MapProp prop)
    {
        hash = Append(hash, (int)prop.Type);
        hash = Append(hash, prop.LocalTileX);
        hash = Append(hash, prop.LocalTileY);
        hash = Append(hash, BitConverter.SingleToInt32Bits(prop.WorldPositionX));
        hash = Append(hash, BitConverter.SingleToInt32Bits(prop.WorldPositionY));
        hash = Append(hash, BitConverter.SingleToInt32Bits(prop.Radius));
        hash = Append(hash, BitConverter.SingleToInt32Bits(prop.CollisionRadius));
        hash = Append(hash, prop.IsSolid ? 1 : 0);
        hash = Append(hash, unchecked((int)prop.ColorPrimary));
        hash = Append(hash, unchecked((int)prop.ColorSecondary));
        return Append(hash, BitConverter.SingleToInt32Bits(prop.Scale));
    }

    private static ulong Append(ulong hash, int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        return Fnv1a64.Append(hash, bytes);
    }
}
