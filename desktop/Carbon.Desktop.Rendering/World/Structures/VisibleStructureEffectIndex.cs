// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Caches sparse coordinates of light/particle-emitting structures (<see cref="StructureKind.Campfire"/>, lit
/// <see cref="StructureKind.Furnace"/>, <see cref="StructureKind.AirshipBalloon"/>, and <see cref="StructureKind.RoofPillar"/>)
/// keyed by <see cref="BuildingGrid.Revision"/> so renderers iterate only active entries instead of scanning the full viewport.
/// </summary>
internal sealed class VisibleStructureEffectIndex
{
    private static readonly ConditionalWeakTable<BuildingGrid, VisibleStructureEffectIndex> s_byGrid = new();

    private readonly List<(int Tx, int Ty)> _campfires = [];
    private readonly List<(int Tx, int Ty)> _openFurnaces = [];
    private readonly List<(int Tx, int Ty)> _airshipBalloons = [];
    private readonly List<(int Tx, int Ty)> _roofPillars = [];
    private readonly List<(int Tx, int Ty)> _caveEntrances = [];
    private readonly List<(int Tx, int Ty)> _caveExits = [];
    private int _revision = -1;

    public IReadOnlyList<(int Tx, int Ty)> Campfires => _campfires;

    public IReadOnlyList<(int Tx, int Ty)> OpenFurnaces => _openFurnaces;

    public IReadOnlyList<(int Tx, int Ty)> AirshipBalloons => _airshipBalloons;

    public IReadOnlyList<(int Tx, int Ty)> RoofPillars => _roofPillars;

    public IReadOnlyList<(int Tx, int Ty)> CaveEntrances => _caveEntrances;

    public IReadOnlyList<(int Tx, int Ty)> CaveExits => _caveExits;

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

    private void Rebuild(BuildingGrid buildings, int revision)
    {
        _campfires.Clear();
        _openFurnaces.Clear();
        _airshipBalloons.Clear();
        _roofPillars.Clear();
        _caveEntrances.Clear();
        _caveExits.Clear();

        if (buildings.StructureCount > 0)
        {
            foreach (KeyValuePair<(int X, int Y), StructureTile> kvp in buildings.PlacedStructures)
            {
                StructureTile st = kvp.Value;
                if (st.IsDestroyed)
                {
                    continue;
                }

                if (st.Type == StructureKind.Campfire)
                {
                    _campfires.Add(kvp.Key);
                }
                else if (st.Type == StructureKind.Furnace && st.DoorState == DoorState.Open)
                {
                    _openFurnaces.Add(kvp.Key);
                }
                else if (st.Type == StructureKind.AirshipBalloon)
                {
                    _airshipBalloons.Add(kvp.Key);
                }
                else if (st.Type == StructureKind.RoofPillar)
                {
                    _roofPillars.Add(kvp.Key);
                }
                else if (st.Type == StructureKind.CaveEntrance)
                {
                    _caveEntrances.Add(kvp.Key);
                }
                else if (st.Type == StructureKind.CaveExit)
                {
                    _caveExits.Add(kvp.Key);
                }
            }
        }

        _revision = revision;
    }
}
