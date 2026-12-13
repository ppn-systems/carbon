// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Caches sparse coordinates of light/particle-emitting structures (<see cref="StructureKind.Campfire"/>, lit
/// <see cref="StructureKind.Furnace"/>, <see cref="StructureKind.AirshipBalloon"/>, <see cref="StructureKind.RoofPillar"/>,
/// <see cref="StructureKind.StandingTorch"/>, <see cref="StructureKind.WallTorch"/>, <see cref="StructureKind.CookingPot"/>,
/// and <see cref="StructureKind.Waystone"/>) keyed by <see cref="BuildingGrid.Revision"/> so renderers iterate only active
/// entries instead of scanning the full viewport.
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
    private readonly List<(int Tx, int Ty)> _standingTorches = [];
    private readonly List<(int Tx, int Ty)> _wallTorches = [];
    private readonly List<(int Tx, int Ty)> _cookingPots = [];
    private readonly List<(int Tx, int Ty)> _waystones = [];
    private int _revision = -1;

    public IReadOnlyList<(int Tx, int Ty)> Campfires => _campfires;

    public IReadOnlyList<(int Tx, int Ty)> OpenFurnaces => _openFurnaces;

    public IReadOnlyList<(int Tx, int Ty)> AirshipBalloons => _airshipBalloons;

    public IReadOnlyList<(int Tx, int Ty)> RoofPillars => _roofPillars;

    public IReadOnlyList<(int Tx, int Ty)> CaveEntrances => _caveEntrances;

    public IReadOnlyList<(int Tx, int Ty)> CaveExits => _caveExits;

    public IReadOnlyList<(int Tx, int Ty)> StandingTorches => _standingTorches;

    public IReadOnlyList<(int Tx, int Ty)> WallTorches => _wallTorches;

    public IReadOnlyList<(int Tx, int Ty)> CookingPots => _cookingPots;

    public IReadOnlyList<(int Tx, int Ty)> Waystones => _waystones;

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
        _standingTorches.Clear();
        _wallTorches.Clear();
        _cookingPots.Clear();
        _waystones.Clear();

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
                else if (st.Type == StructureKind.StandingTorch)
                {
                    _standingTorches.Add(kvp.Key);
                }
                else if (st.Type == StructureKind.WallTorch)
                {
                    _wallTorches.Add(kvp.Key);
                }
                else if (st.Type == StructureKind.CookingPot)
                {
                    _cookingPots.Add(kvp.Key);
                }
                else if (st.Type == StructureKind.Waystone)
                {
                    _waystones.Add(kvp.Key);
                }
            }
        }

        _revision = revision;
    }
}
