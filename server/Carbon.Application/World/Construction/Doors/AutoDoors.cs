// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction.Doors;

/// <summary>
/// Zero-allocation automatic door controller: opens closed doors when an authorized alive player
/// approaches within reach, keeps tracked open doors open while occupied, and closes them after their hold delay
/// elapses while respecting <see cref="DoorState.HoldOpen"/> (ADR-046 D4).
/// </summary>
internal sealed class AutoDoors(
    BuildingGrid grid,
    RecordBook records,
    IBuildPermissions permissions,
    StructureCatalog catalog,
    float tileSize)
{
    private const float ApproachRadiusTiles = 1.25f;
    private const int MinAutoCloseTicks = 60;

    private readonly Dictionary<(int X, int Y), int> _openTimers = new();
    private readonly Dictionary<(int X, int Y), int> _suppressedTimers = new();
    private readonly List<(int X, int Y)> _keysScratch = new();

    /// <summary>Temporarily prevents auto-open on a door after a player manually closes it.</summary>
    public void SuppressAutoOpen(int tileX, int tileY, int ticks = MinAutoCloseTicks)
    {
        _ = _openTimers.Remove((tileX, tileY));
        _suppressedTimers[(tileX, tileY)] = Math.Max(1, ticks);
    }

    /// <summary>Advances automatic door open/close state by one fixed simulation tick.</summary>
    public void StepTick(
        ReadOnlySpan<DoorActor> actors,
        Func<int, int, bool> isTileBlocked,
        Action<int, int> onDoorChanged,
        Func<int, int, bool>? isHostileNearDoor = null)
    {
        ArgumentNullException.ThrowIfNull(isTileBlocked);
        ArgumentNullException.ThrowIfNull(onDoorChanged);

        this.CountDownSuppressed();
        for (int i = 0; i < actors.Length; i++)
        {
            this.OpenAround(in actors[i], onDoorChanged, isHostileNearDoor);
        }

        this.CloseThoseLeft(actors, isTileBlocked, onDoorChanged);
    }

    private void CountDownSuppressed()
    {
        ReadOnlySpan<(int X, int Y)> doors = this.KeysOf(_suppressedTimers);
        for (int i = 0; i < doors.Length; i++)
        {
            int remaining = _suppressedTimers[doors[i]] - 1;
            if (remaining <= 0)
            {
                _ = _suppressedTimers.Remove(doors[i]);
            }
            else
            {
                _suppressedTimers[doors[i]] = remaining;
            }
        }
    }

    // Opens the doors within an actor's reach that it may pass, and has those that stand open wait anew.
    private void OpenAround(in DoorActor actor, Action<int, int> onDoorChanged, Func<int, int, bool>? isHostileNearDoor)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int tx = actor.TileX + dx;
                int ty = actor.TileY + dy;
                if (!this.IsWithinReach(in actor, tx, ty) ||
                    !grid.TryGetStructure(tx, ty, out StructureTile door) || door.Category != StructureCategory.Door ||
                    !this.CanPass(in actor, tx, ty))
                {
                    continue;
                }

                if (door.DoorState == DoorState.Open)
                {
                    _openTimers[(tx, ty)] = this.HoldTicksOf(door.Type);
                }
                else if (door.DoorState == DoorState.Closed &&
                    !_suppressedTimers.ContainsKey((tx, ty)) &&
                    (isHostileNearDoor is null || !isHostileNearDoor(tx, ty)) &&
                    grid.SetDoorState(tx, ty, DoorState.Open, out _))
                {
                    _openTimers[(tx, ty)] = this.HoldTicksOf(door.Type);
                    onDoorChanged(tx, ty);
                }
            }
        }
    }

    // Closes the doors nobody has stood at for their time.
    private void CloseThoseLeft(ReadOnlySpan<DoorActor> actors, Func<int, int, bool> isTileBlocked, Action<int, int> onDoorChanged)
    {
        ReadOnlySpan<(int X, int Y)> doors = this.KeysOf(_openTimers);
        for (int i = 0; i < doors.Length; i++)
        {
            (int tx, int ty) = doors[i];
            if (!grid.TryGetStructure(tx, ty, out StructureTile door) ||
                door.Category != StructureCategory.Door ||
                door.DoorState != DoorState.Open)
            {
                _ = _openTimers.Remove((tx, ty));
                continue;
            }

            if (isTileBlocked(tx, ty) || this.IsAnyoneAt(actors, tx, ty))
            {
                _openTimers[(tx, ty)] = this.HoldTicksOf(door.Type);
                continue;
            }

            int remaining = _openTimers[(tx, ty)] - 1;
            if (remaining > 0)
            {
                _openTimers[(tx, ty)] = remaining;
                continue;
            }

            _ = _openTimers.Remove((tx, ty));
            if (grid.SetDoorState(tx, ty, DoorState.Closed, out _))
            {
                onDoorChanged(tx, ty);
            }
        }
    }

    // The doors of a table copied out, so that the table may change while they are gone through.
    private ReadOnlySpan<(int X, int Y)> KeysOf(Dictionary<(int X, int Y), int> timers)
    {
        _keysScratch.Clear();
        foreach (KeyValuePair<(int X, int Y), int> timer in timers)
        {
            _keysScratch.Add(timer.Key);
        }

        return CollectionsMarshal.AsSpan(_keysScratch);
    }

    private int HoldTicksOf(StructureKind type) =>
        catalog.TryGet(type, out StructureDefinition def)
            ? Math.Max(MinAutoCloseTicks, def.DoorOpenTicks * 4)
            : MinAutoCloseTicks;

    private bool IsWithinReach(in DoorActor actor, int tx, int ty)
    {
        float invTile = 1f / tileSize;
        float dx = tx + 0.5f - (actor.WorldX * invTile);
        float dy = ty + 0.5f - (actor.WorldY * invTile);
        return (dx * dx) + (dy * dy) <= ApproachRadiusTiles * ApproachRadiusTiles;
    }

    private bool CanPass(in DoorActor actor, int tx, int ty) =>
        !records.TryGetRecord(tx, ty, out StructureRecord record) ||
        record.OwnerId == 0UL ||
        StructureOwners.IsFaction(record.OwnerId) ||
        permissions.CanModify(actor.OwnerId, record.OwnerId);

    private bool IsAnyoneAt(ReadOnlySpan<DoorActor> actors, int tx, int ty)
    {
        for (int i = 0; i < actors.Length; i++)
        {
            if (this.IsWithinReach(in actors[i], tx, ty) && this.CanPass(in actors[i], tx, ty))
            {
                return true;
            }
        }

        return false;
    }
}
