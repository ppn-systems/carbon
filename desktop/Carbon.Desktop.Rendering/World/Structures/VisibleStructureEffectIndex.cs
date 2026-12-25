// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Caches sparse coordinates of light/particle-emitting structures (<see cref="StructureKind.Campfire"/>, lit
/// <see cref="StructureKind.Furnace"/>, <see cref="StructureKind.AirshipBalloon"/>, <see cref="StructureKind.RoofPillar"/>,
/// <see cref="StructureKind.CaveEntrance"/>, <see cref="StructureKind.CaveExit"/>, <see cref="StructureKind.StandingTorch"/>,
/// <see cref="StructureKind.WallTorch"/>, <see cref="StructureKind.CookingPot"/>, and <see cref="StructureKind.Waystone"/>)
/// keyed by <see cref="BuildingGrid.Revision"/> and <see cref="ChunkWorld2D.ResidencyRevision"/> so renderers iterate only
/// active entries instead of scanning the full viewport.
/// </summary>
internal sealed class VisibleStructureEffectIndex
{
    private static readonly StructureKind[] s_trackedKinds =
    [
        StructureKind.Campfire,
        StructureKind.Furnace,
        StructureKind.AirshipBalloon,
        StructureKind.RoofPillar,
        StructureKind.CaveEntrance,
        StructureKind.CaveExit,
        StructureKind.StandingTorch,
        StructureKind.WallTorch,
        StructureKind.CookingPot,
        StructureKind.Waystone,
    ];

    private readonly Dictionary<StructureKind, List<(int Tx, int Ty)>> _buckets = CreateBuckets();
    private int _revision = -1;
    private int _residency = -1;

    /// <summary>Gets a zero-allocation span of cached coordinates for <paramref name="kind"/>.</summary>
    public ReadOnlySpan<(int Tx, int Ty)> GetSpan(StructureKind kind) =>
        _buckets.TryGetValue(kind, out List<(int Tx, int Ty)>? list)
            ? CollectionsMarshal.AsSpan(list)
            : ReadOnlySpan<(int Tx, int Ty)>.Empty;

    /// <summary>Refreshes the index if the structures or the loaded chunks changed.</summary>
    public void Refresh(ChunkWorld2D chunkWorld)
    {
        ArgumentNullException.ThrowIfNull(chunkWorld);
        int revision = chunkWorld.Buildings.Revision;
        int residency = chunkWorld.ResidencyRevision;
        if (_revision != revision || _residency != residency)
        {
            _revision = revision;
            _residency = residency;
            this.Rebuild(chunkWorld);
        }
    }

    /// <summary>Clears cached coordinates and resets the tracked revision on world rebind.</summary>
    public void Reset()
    {
        for (int i = 0; i < s_trackedKinds.Length; i++)
        {
            _buckets[s_trackedKinds[i]].Clear();
        }

        _revision = -1;
        _residency = -1;
    }

    private static Dictionary<StructureKind, List<(int Tx, int Ty)>> CreateBuckets()
    {
        Dictionary<StructureKind, List<(int Tx, int Ty)>> buckets = new(s_trackedKinds.Length);
        for (int i = 0; i < s_trackedKinds.Length; i++)
        {
            buckets[s_trackedKinds[i]] = [];
        }

        return buckets;
    }

    private void Rebuild(ChunkWorld2D chunkWorld)
    {
        for (int i = 0; i < s_trackedKinds.Length; i++)
        {
            _buckets[s_trackedKinds[i]].Clear();
        }

        BuildingGrid buildings = chunkWorld.Buildings;
        if (buildings.StructureCount > 0)
        {
            foreach (Chunk2D chunk in chunkWorld.ActiveChunks)
            {
                int baseCellX = chunk.ChunkX << 1;
                int baseCellY = chunk.ChunkY << 1;
                for (int cy = 0; cy < 2; cy++)
                {
                    int by = baseCellY + cy;
                    int startY = by << 4;
                    for (int cx = 0; cx < 2; cx++)
                    {
                        int bx = baseCellX + cx;
                        if (!buildings.HasStructuresInCell(bx, by))
                        {
                            continue;
                        }

                        int startX = bx << 4;
                        for (int wy = startY; wy < startY + 16; wy++)
                        {
                            for (int wx = startX; wx < startX + 16; wx++)
                            {
                                if (!buildings.TryGetStructure(wx, wy, out StructureTile st) || st.IsDestroyed)
                                {
                                    continue;
                                }

                                if (st.Type == StructureKind.Furnace && st.DoorState != DoorState.Open)
                                {
                                    continue;
                                }

                                if (_buckets.TryGetValue(st.Type, out List<(int Tx, int Ty)>? bucket))
                                {
                                    bucket.Add((wx, wy));
                                }
                            }
                        }
                    }
                }
            }
        }
    }
}
