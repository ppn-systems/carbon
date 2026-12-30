// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Terrain.Marks;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// What the sky does to every tile of one chunk, asked when it is baked. Whether a tile is under a roof costs a search of
/// the ground around it, and the whole of open country answers no: so the tiles are taken a patch at a time, the tiles
/// that no wall or door parts, and an open patch is asked once. Only a patch that is enclosed is asked tile by tile.
/// </summary>
internal sealed class ChunkSky
{
    private const int Size = Chunk2D.Size;
    private const int Margin = RoomDetector.DefaultMaxRoofSpan;
    private const int Around = Size + (2 * Margin);

    private readonly SkyReach[] _reach = new SkyReach[Size * Size];
    private readonly bool[] _seen = new bool[Size * Size];
    private readonly bool[] _supports = new bool[Around * Around];
    private readonly int[] _patch = new int[Size * Size];

    /// <summary>Gets what the sky does to the tile at (<paramref name="lx"/>, <paramref name="ly"/>) of the chunk asked last.</summary>
    public SkyReach this[int lx, int ly] => _reach[(ly * Size) + lx];

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Ask(Chunk2D chunk, ChunkWorld2D world)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        ArgumentNullException.ThrowIfNull(world);
        Array.Clear(_seen);
        int baseX = chunk.ChunkX * Size;
        int baseY = chunk.ChunkY * Size;
        BuildingGrid buildings = world.Buildings;
        bool built = buildings.StructureCount > 0 && this.FindSupports(buildings, baseX, baseY);
        for (int i = 0; i < _reach.Length; i++)
        {
            if (_seen[i])
            {
                continue;
            }

            if (!built || buildings.IsRoomBoundaryAt(baseX + (i % Size), baseY + (i / Size)))
            {
                _seen[i] = true;
                this.Set(chunk, world, i, built && buildings.Roofs.IsRoofedAt(baseX + (i % Size), baseY + (i / Size)));
                continue;
            }

            int count = this.Gather(buildings, baseX, baseY, i);
            bool enclosed = this.IsEnclosed(buildings, baseX, baseY, count);
            for (int k = 0; k < count; k++)
            {
                int tile = _patch[k];
                int wtx = baseX + (tile % Size);
                int wty = baseY + (tile / Size);
                bool asked = enclosed || (buildings.TryGetStructure(wtx, wty, out StructureTile stands) && stands.HasRoof);
                this.Set(chunk, world, tile, asked && buildings.Roofs.IsRoofedAt(wtx, wty));
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Set(Chunk2D chunk, ChunkWorld2D world, int i, bool roofed)
    {
        ref readonly MapTile tile = ref chunk.GetTile(i % Size, i / Size);
        int tx = (chunk.ChunkX * Size) + (i % Size);
        int ty = (chunk.ChunkY * Size) + (i / Size);
        if (roofed && OpenPillar.At(world, tx, ty))
        {
            roofed = false;
        }

        // A bridge deck is open to the sky, though water lies under it.
        _reach[i] = !roofed && WaterWading.IsWater(tile.Biome) && world.Buildings.Bridges.IsBridgeAt(tx, ty)
            ? SkyReachRule.Bank(world, tx, ty)
            : SkyReachRule.Of(in tile, roofed);
    }

    // Marks what a roof can rest on within reach of the chunk.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private bool FindSupports(BuildingGrid buildings, int baseX, int baseY)
    {
        bool any = false;
        for (int y = 0; y < Around; y++)
        {
            for (int x = 0; x < Around; x++)
            {
                bool support = buildings.Roofs.SupportsRoofAt(baseX + x - Margin, baseY + y - Margin);
                _supports[(y * Around) + x] = support;
                any |= support;
            }
        }

        return any;
    }

    // The tiles of the chunk joined to one tile without crossing a wall or a door.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private int Gather(BuildingGrid buildings, int baseX, int baseY, int from)
    {
        _seen[from] = true;
        _patch[0] = from;
        int count = 1;
        for (int head = 0; head < count; head++)
        {
            int lx = _patch[head] % Size;
            int ly = _patch[head] / Size;
            count = this.Take(buildings, baseX, baseY, lx - 1, ly, count);
            count = this.Take(buildings, baseX, baseY, lx + 1, ly, count);
            count = this.Take(buildings, baseX, baseY, lx, ly - 1, count);
            count = this.Take(buildings, baseX, baseY, lx, ly + 1, count);
        }

        return count;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private int Take(BuildingGrid buildings, int baseX, int baseY, int lx, int ly, int count)
    {
        if ((uint)lx >= Size || (uint)ly >= Size)
        {
            return count;
        }

        int i = (ly * Size) + lx;
        if (_seen[i] || buildings.IsRoomBoundaryAt(baseX + lx, baseY + ly))
        {
            return count;
        }

        _seen[i] = true;
        _patch[count] = i;
        return count + 1;
    }

    // One tile that a roof could cover answers for the whole patch: enclosed or not is the same for all of it.
    private bool IsEnclosed(BuildingGrid buildings, int baseX, int baseY, int count)
    {
        for (int k = 0; k < count; k++)
        {
            int lx = _patch[k] % Size;
            int ly = _patch[k] / Size;
            if (this.HasSupport(lx, ly) && !buildings.Roofs.IsNoRoofAt(baseX + lx, baseY + ly))
            {
                return buildings.Roofs.IsRoofedAt(baseX + lx, baseY + ly);
            }
        }

        return false;
    }

    private bool HasSupport(int lx, int ly)
    {
        for (int y = ly; y <= ly + (2 * Margin); y++)
        {
            for (int x = lx; x <= lx + (2 * Margin); x++)
            {
                if (_supports[(y * Around) + x])
                {
                    return true;
                }
            }
        }

        return false;
    }
}
