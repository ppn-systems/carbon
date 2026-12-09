// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Networking;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed partial class DeltaSyncAndDeterminismTests
{
    [Fact]
    public void MapsSource_UsesNoPlatformDependentMath()
    {
        // Sin/Cos/Log/Exp/Pow/Atan come from the platform math library and may differ in the last bit between
        // x64, ARM64 and WebAssembly; server and client would then generate different worlds. Use
        // DeterministicMath or exact tables instead. (+ - * / Sqrt Abs Floor Min Max are exact everywhere.)
        string root = FindMapsSource();
        string[] offenders =
        [
            .. Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => File.ReadAllLines(f).Select((line, i) => (f, i, line)))
            .Where(x => !x.line.TrimStart().StartsWith("//", StringComparison.Ordinal) && BannedMath().IsMatch(x.line))
            .Select(x => $"{Path.GetFileName(x.f)}:{x.i + 1}"),
        ];

        Assert.Empty(offenders);
    }

    [Fact]
    public void ChunkDelta_SerializeRoundTrip_RebuildsTheSameChunk()
    {
        ChunkWorld2D server = new(new ProceduralWorldGenerator(42UL));
        (int sx, int sy) = server.SpawnTile;
        MapTile edited = server.GetTileAtWorld(sx + 3, sy) with { Variant = 2, HeightLevel = 1 };
        server.SetTileAtWorld(sx + 3, sy, edited);
        (int px, int py) = FindDestructibleProp(server);
        Assert.True(server.TryDamagePropAt(px, py, 9999f, out _));

        ChunkWorld2D client = new(new ProceduralWorldGenerator(42UL));
        foreach (ChunkDelta delta in server.Deltas)
        {
            byte[] bytes = delta.Serialize(currentTick: 0);
            ChunkDelta decoded = ChunkDelta.Deserialize(bytes, currentTick: 0);
            Assert.Equal(bytes, decoded.Serialize(currentTick: 0));
            Assert.Equal(delta.Revision, decoded.Revision);
            client.ImportDelta(decoded);
        }

        Assert.Equal(edited, client.GetTileAtWorld(sx + 3, sy));
        Chunk2D a = server.GetOrCreateChunk(Chunk2D.ToChunkCoord(px), Chunk2D.ToChunkCoord(py));
        Chunk2D b = client.GetOrCreateChunk(Chunk2D.ToChunkCoord(px), Chunk2D.ToChunkCoord(py));
        Assert.Equal(a.Props, b.Props);
    }

    [Fact]
    public void ChunkDelta_FromOlderGenerator_KeepsTileEditsAndDropsPropStates()
    {
        ChunkDelta delta = new(1, 2);
        MapTile tile = new(Biomes.BiomeKind.BeachSand, 0.5f, 0.5f, 0.5f, false, 1, 0);
        StructureTile wall = StructureTile.CreateWall(StructureKind.StoneWall, StructureMaterial.Stone);
        delta.SetTile(4, 5, tile);
        delta.SetStructure(2, 3, in wall);
        delta.SetPropState(6, 7, PropDestructibility.Create(10f) with { IsDestroyed = true });

        byte[] bytes = delta.Serialize(currentTick: 0);
        bytes[1] = ProceduralWorldGenerator.GeneratorVersion - 1; // recorded by the previous generator
        bytes[2] = 0;
        ChunkDelta old = ChunkDelta.Deserialize(bytes, currentTick: 0);

        ChunkDelta migrated = old.MigrateTo(ProceduralWorldGenerator.GeneratorVersion);
        Assert.Equal(ProceduralWorldGenerator.GeneratorVersion, migrated.GeneratorVersion);
        Assert.Equal(tile, migrated.Tiles[ChunkDelta.ToLocalIndex(4, 5)]);
        Assert.Equal(wall, migrated.Structures[ChunkDelta.ToLocalIndex(2, 3)]);
        Assert.Empty(migrated.PropStates);
        Assert.True(migrated.Revision > old.Revision);
        Assert.Same(migrated, migrated.MigrateTo(ProceduralWorldGenerator.GeneratorVersion));
    }

    [Fact]
    public void ChunkDelta_StructuresRoundTripAndDemolition_SyncsBuildingGridAndCollision()
    {
        ChunkWorld2D server = new(new ProceduralWorldGenerator(42UL), tileSize: 32f);
        (int sx, int sy) = server.SpawnTile;

        Assert.Equal(
            PlacementValidationOutcome.Success,
            server.Buildings.TryPlaceStructure(sx, sy, StructureKind.StoneWall, BiomeKind.LushPlains, false, out _));
        Assert.Equal(
            PlacementValidationOutcome.Success,
            server.Buildings.TryPlaceStructure(sx + 1, sy, StructureKind.WoodDoor, BiomeKind.LushPlains, false, out _));
        Assert.True(server.Buildings.ToggleDoor(sx + 1, sy, out _));
        Assert.True(server.Buildings.ApplyDamage(sx, sy, 50f, out StructureTile damagedWall));

        ChunkWorld2D client = new(new ProceduralWorldGenerator(42UL), tileSize: 32f);
        foreach (ChunkDelta delta in server.Deltas)
        {
            byte[] encoded = delta.Serialize(currentTick: 0);
            ChunkDelta decoded = ChunkDelta.Deserialize(encoded, currentTick: 0);
            Assert.Equal(encoded, decoded.Serialize(currentTick: 0));
            client.ImportDelta(decoded);
        }

        Assert.True(client.Buildings.TryGetStructure(sx, sy, out StructureTile clientWall));
        Assert.Equal(damagedWall.CurrentDurability, clientWall.CurrentDurability);
        Assert.True(client.Buildings.IsSolidAt(sx, sy));

        Assert.True(client.Buildings.TryGetStructure(sx + 1, sy, out StructureTile clientDoor));
        Assert.Equal(DoorState.Open, clientDoor.DoorState);
        Assert.False(client.Buildings.IsSolidAt(sx + 1, sy));

        // Collision on client blocks against the synced wall
        Vector2 probe = new((sx * 32f) - 4f, (sy * 32f) + 16f);
        Assert.True(client.ResolveEntityCollision(ref probe, radius: 8f, out _));

        // Demolish on server and re-sync delta to client
        Assert.True(server.Buildings.TryDemolishStructure(sx, sy));
        Assert.True(server.TryGetDelta(Chunk2D.ToChunkCoord(sx), Chunk2D.ToChunkCoord(sy), out ChunkDelta? updatedDelta));
        client.ImportDelta(ChunkDelta.Deserialize(updatedDelta!.Serialize(currentTick: 0), currentTick: 0));

        Assert.False(client.Buildings.TryGetStructure(sx, sy, out _));
        Assert.False(client.Buildings.IsSolidAt(sx, sy));
    }

    [Fact]
    public void ChunkDeltaPacketMapper_ToAndFromPacket_PreservesTilesPropsAndStructures()
    {
        ChunkDelta source = new(3, -2);
        MapTile tile = new(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, IsSolid: true, Variant: 4, HeightLevel: 2);
        source.SetTile(5, 6, in tile);
        source.SetPropState(7, 8, new PropDestructibility(true, 100f, 35f, 1, false));
        StructureTile door = StructureTile.CreateDoor(StructureKind.WoodDoor, StructureMaterial.Wood)
            .ApplyDamage(25f)
            .WithDoorState(DoorState.Open)
            .WithConnectivity(WallConnectivityMask.East | WallConnectivityMask.West);
        source.SetStructure(9, 10, in door);
        source.RestoreRevision(42);

        Carbon.Contracts.Maps.S2C.MapChunkDelta packet = ChunkDeltaPacketMapper.ToPacket(source);
        Assert.Equal(source.ChunkX, packet.ChunkX);
        Assert.Equal(source.ChunkY, packet.ChunkY);
        Assert.Equal(42U, packet.Revision);

        ChunkDelta roundTripped = ChunkDeltaPacketMapper.FromPacket(packet);
        Assert.Equal(42U, roundTripped.Revision);
        Assert.True(roundTripped.Tiles.TryGetValue(ChunkDelta.ToLocalIndex(5, 6), out MapTile rtTile));
        Assert.Equal(BiomeKind.LushPlains, rtTile.Biome);
        Assert.True(rtTile.IsSolid);
        Assert.Equal((byte)4, rtTile.Variant);
        Assert.Equal((byte)2, rtTile.HeightLevel);

        Assert.True(roundTripped.PropStates.TryGetValue(ChunkDelta.ToLocalIndex(7, 8), out PropDestructibility rtProp));
        Assert.Equal(35f, rtProp.CurrentDurability);

        Assert.True(roundTripped.Structures.TryGetValue(ChunkDelta.ToLocalIndex(9, 10), out StructureTile rtStruct));
        Assert.Equal(StructureKind.WoodDoor, rtStruct.Type);
        Assert.Equal(75f, rtStruct.CurrentDurability);
        Assert.Equal(DoorState.Open, rtStruct.DoorState);
        Assert.Equal(WallConnectivityMask.East | WallConnectivityMask.West, rtStruct.Connectivity);
    }

    [Fact]
    public void ChunkDelta_Deserialize_RejectsCorruptData()
    {
        ChunkDelta delta = new(0, 0);
        delta.SetTile(1, 1, new MapTile(Biomes.BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0, 0));
        byte[] bytes = delta.Serialize(currentTick: 0);

        _ = Assert.Throws<FormatException>(() => ChunkDelta.Deserialize(bytes.AsSpan(0, bytes.Length - 3), currentTick: 0));
        bytes[0] = 99;
        _ = Assert.Throws<FormatException>(() => ChunkDelta.Deserialize(bytes, currentTick: 0));
    }

    [GeneratedRegex(@"\bMathF?\.(Sin|Cos|Tan|Asin|Acos|Atan|Atan2|Log|Log2|Log10|Exp|Pow|Cbrt|Sinh|Cosh|Tanh)\s*\(")]
    private static partial Regex BannedMath();

    private static string FindMapsSource()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "engine", "Carbon.Maps")))
        {
            dir = dir.Parent;
        }

        return dir == null
            ? throw new DirectoryNotFoundException("engine/Carbon.Maps not found above the test directory.")
            : Path.Combine(dir.FullName, "engine", "Carbon.Maps");
    }

    private static (int X, int Y) FindDestructibleProp(ChunkWorld2D world)
    {
        for (int cy = -3; cy <= 3; cy++)
        {
            for (int cx = -3; cx <= 3; cx++)
            {
                Chunk2D chunk = world.GetOrCreateChunk(cx, cy);
                foreach (MapProp prop in chunk.Props)
                {
                    if (prop.Destructibility.IsDestructible)
                    {
                        return ((cx * Chunk2D.Size) + prop.LocalTileX, (cy * Chunk2D.Size) + prop.LocalTileY);
                    }
                }
            }
        }

        throw new InvalidOperationException("No destructible prop near the origin.");
    }
}
