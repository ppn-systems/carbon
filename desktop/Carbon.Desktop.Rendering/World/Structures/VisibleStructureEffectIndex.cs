// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Caches sparse coordinates of light/particle-emitting structures (<see cref="StructureKind.Campfire"/>, lit
/// <see cref="StructureKind.Furnace"/>, <see cref="StructureKind.AirshipBalloon"/>, <see cref="StructureKind.RoofPillar"/>,
/// <see cref="StructureKind.CaveEntrance"/>, <see cref="StructureKind.CaveExit"/>, <see cref="StructureKind.StandingTorch"/>,
/// <see cref="StructureKind.WallTorch"/>, <see cref="StructureKind.CookingPot"/>, and <see cref="StructureKind.Waystone"/>)
/// keyed by <see cref="BuildingGrid.Revision"/> so renderers iterate only active entries instead of scanning the full viewport.
/// </summary>
internal sealed class VisibleStructureEffectIndex
{
    private static readonly ConditionalWeakTable<BuildingGrid, VisibleStructureEffectIndex> s_byGrid = new();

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

    public IReadOnlyList<(int Tx, int Ty)> Campfires => this.Get(StructureKind.Campfire);

    public IReadOnlyList<(int Tx, int Ty)> OpenFurnaces => this.Get(StructureKind.Furnace);

    public IReadOnlyList<(int Tx, int Ty)> AirshipBalloons => this.Get(StructureKind.AirshipBalloon);

    public IReadOnlyList<(int Tx, int Ty)> RoofPillars => this.Get(StructureKind.RoofPillar);

    public IReadOnlyList<(int Tx, int Ty)> CaveEntrances => this.Get(StructureKind.CaveEntrance);

    public IReadOnlyList<(int Tx, int Ty)> CaveExits => this.Get(StructureKind.CaveExit);

    public IReadOnlyList<(int Tx, int Ty)> StandingTorches => this.Get(StructureKind.StandingTorch);

    public IReadOnlyList<(int Tx, int Ty)> WallTorches => this.Get(StructureKind.WallTorch);

    public IReadOnlyList<(int Tx, int Ty)> CookingPots => this.Get(StructureKind.CookingPot);

    public IReadOnlyList<(int Tx, int Ty)> Waystones => this.Get(StructureKind.Waystone);

    public IReadOnlyList<(int Tx, int Ty)> Get(StructureKind kind) =>
        _buckets.TryGetValue(kind, out List<(int Tx, int Ty)>? list) ? list : [];

    public static VisibleStructureEffectIndex GetSnapshot(BuildingGrid buildings)
    {
        VisibleStructureEffectIndex index = s_byGrid.GetOrCreateValue(buildings);
        int revision = buildings.Revision;
        if (index._revision != revision)
        {
            index.Rebuild(buildings, revision);
        }

        return index;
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

    private void Rebuild(BuildingGrid buildings, int revision)
    {
        for (int i = 0; i < s_trackedKinds.Length; i++)
        {
            _buckets[s_trackedKinds[i]].Clear();
        }

        if (buildings.StructureCount > 0)
        {
            foreach (KeyValuePair<(int X, int Y), StructureTile> kvp in buildings.PlacedStructures)
            {
                StructureTile st = kvp.Value;
                if (st.IsDestroyed)
                {
                    continue;
                }

                if (st.Type == StructureKind.Furnace && st.DoorState != DoorState.Open)
                {
                    continue;
                }

                if (_buckets.TryGetValue(st.Type, out List<(int Tx, int Ty)>? bucket))
                {
                    bucket.Add(kvp.Key);
                }
            }
        }

        _revision = revision;
    }
}
