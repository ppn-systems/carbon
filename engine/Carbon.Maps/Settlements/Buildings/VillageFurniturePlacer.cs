// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building.Structures;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Settlements.Buildings;

/// <summary>
/// Places furniture and the building's NPC in a divided shell so that every free tile stays reachable and doorways stay clear.
/// </summary>
internal sealed class VillageFurniturePlacer
{
    private readonly StructureCatalog _structures;
    private readonly FloorOccupancy _occupancy;
    private readonly RoomReach _reach;
    private readonly FurnitureSpots _spots;

    /// <summary>Initializes a new instance of the <see cref="VillageFurniturePlacer"/> class.</summary>
    /// <param name="shell">The finished walls, doors and apron.</param>
    /// <param name="plan">The labelled rooms of <paramref name="shell"/>.</param>
    /// <param name="structures">Building catalog whose footprints size the furniture.</param>
    public VillageFurniturePlacer(VillageBuildingShell shell, VillageRoomPlan plan, StructureCatalog structures)
    {
        _structures = structures;
        _occupancy = new FloorOccupancy(shell);
        _reach = new RoomReach(shell, _occupancy);
        _spots = new FurnitureSpots(shell, plan, _occupancy);
    }

    public List<VillageFurniture> Furniture { get; } = [];

    public (int X, int Y)? Npc { get; private set; }

    public bool TryPlaceBed(int room, ref DeterministicRandom rng) =>
        this.TryPlace(StructureKind.WoodBed, room, StructureRotation.North, againstWall: true, ref rng) ||
        this.TryPlace(StructureKind.WoodBed, room, StructureRotation.East, againstWall: true, ref rng);

    public bool TryPlaceChest(int room, ref DeterministicRandom rng) =>
        this.TryPlace(StructureKind.WoodChest, room, StructureRotation.North, againstWall: true, avoidDoors: true, ref rng);

    public bool TryPlace(StructureKind type, int room, StructureRotation rotation, bool againstWall, ref DeterministicRandom rng) =>
        this.TryPlace(type, room, rotation, againstWall, avoidDoors: false, ref rng);

    public bool TryPlace(StructureKind type, int room, StructureRotation rotation, bool againstWall, bool avoidDoors, ref DeterministicRandom rng)
    {
        (int fw, int fh) = this.FootprintOf(type, rotation);
        ReadOnlySpan<(int X, int Y)> anchors = _spots.InRoom(room, fw, fh, againstWall, avoidDoors, ref rng);
        foreach ((int ax, int ay) in anchors)
        {
            if (this.TryCommit(type, ax, ay, fw, fh, rotation))
            {
                return true;
            }
        }

        return false;
    }

    // A station with a free tile beside it where the building's NPC stands (the smith at the anvil).
    public bool TryPlaceWithNpc(StructureKind type, int room, ref DeterministicRandom rng)
    {
        ReadOnlySpan<(int X, int Y)> anchors = _spots.InRoom(room, 1, 1, againstWall: false, avoidDoors: false, ref rng);
        foreach ((int ax, int ay) in anchors)
        {
            foreach ((int dx, int dy) in VillageBuildingShell.Neighbours)
            {
                int nx = ax + dx;
                int ny = ay + dy;
                if (!_spots.IsFreeFloor(nx, ny, room) || !this.TryCommit(type, ax, ay, 1, 1, StructureRotation.North))
                {
                    continue;
                }

                this.StationNpc(nx, ny);
                return true;
            }
        }

        return false;
    }

    // Furniture out on the apron (the smithy's yard), optionally with the NPC standing beside it.
    public bool TryPlaceInApron(StructureKind type, bool withNpc, ref DeterministicRandom rng)
    {
        (int fw, int fh) = this.FootprintOf(type, StructureRotation.North);
        foreach ((int ax, int ay) in _spots.InApron(fw, fh, ref rng))
        {
            (int X, int Y)? npc = withNpc ? this.SpotBeside(ax, ay, fw, fh) : null;
            if (withNpc && npc is null)
            {
                continue;
            }

            _occupancy.Block(ax, ay, fw, fh);

            // Every free yard tile (and so the smith's spot) must still be reachable from the yard's open edge.
            if (!_reach.EveryFreeApronReachable())
            {
                _occupancy.Unblock(ax, ay, fw, fh);
                continue;
            }

            this.Furniture.Add(new VillageFurniture(type, ax, ay, StructureRotation.North));
            if (npc is (int nx, int ny))
            {
                this.StationNpc(nx, ny);
            }

            return true;
        }

        return false;
    }

    // A shop counter (two tables side by side) with the shopkeeper behind it, on the side away from the door.
    public bool TryPlaceCounter(int room, ref DeterministicRandom rng)
    {
        ReadOnlySpan<(int X, int Y)> anchors = _spots.InRoom(room, 2, 1, againstWall: false, avoidDoors: false, ref rng);
        foreach ((int ax, int ay) in anchors)
        {
            int ny = ay - 1;
            int nx = ax + (rng.NextBool() ? 0 : 1);
            if (!_spots.IsFreeFloor(nx, ny, room) || !_spots.IsFreeFloor(ax, ay + 1, room) || !_spots.IsFreeFloor(ax + 1, ay + 1, room))
            {
                continue;
            }

            if (!this.TryCommit(StructureKind.WoodTable, ax, ay, 1, 1, StructureRotation.North))
            {
                continue;
            }

            if (!this.TryCommit(StructureKind.WoodTable, ax + 1, ay, 1, 1, StructureRotation.North))
            {
                this.Uncommit(ax, ay, 1, 1);
                continue;
            }

            if (!_reach.IsReachable(nx, ny))
            {
                this.Uncommit(ax, ay, 2, 1);
                continue;
            }

            this.StationNpc(nx, ny);
            return true;
        }

        return false;
    }

    // The NPC of a 1 by 1 apron piece stands on a free yard tile beside it; a larger piece has no such spot.
    private (int X, int Y)? SpotBeside(int ax, int ay, int fw, int fh)
    {
        foreach ((int dx, int dy) in VillageBuildingShell.Neighbours)
        {
            if (fw == 1 && fh == 1 && _spots.IsFreeApron(ax + dx, ay + dy, 1, 1))
            {
                return (ax + dx, ay + dy);
            }
        }

        return null;
    }

    private void StationNpc(int x, int y)
    {
        this.Npc = (x, y);
        _occupancy.Reserve(x, y);
    }

    private bool TryCommit(StructureKind type, int ax, int ay, int fw, int fh, StructureRotation rotation)
    {
        _occupancy.Block(ax, ay, fw, fh);
        if (!_reach.EveryFreeFloorReachable())
        {
            this.Uncommit(ax, ay, fw, fh);
            return false;
        }

        this.Furniture.Add(new VillageFurniture(type, ax, ay, rotation));
        return true;
    }

    private void Uncommit(int ax, int ay, int fw, int fh)
    {
        _occupancy.Unblock(ax, ay, fw, fh);
        for (int k = this.Furniture.Count - 1; k >= 0; k--)
        {
            VillageFurniture f = this.Furniture[k];
            if (f.X >= ax && f.X < ax + fw && f.Y >= ay && f.Y < ay + fh)
            {
                this.Furniture.RemoveAt(k);
            }
        }
    }

    private (int W, int H) FootprintOf(StructureKind type, StructureRotation rotation) =>
        _structures.TryGet(type, out StructureDefinition def) ? def.GetFootprint(rotation) : (1, 1);
}
