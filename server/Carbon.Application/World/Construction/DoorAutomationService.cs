// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction;

/// <summary>
/// Zero-allocation RimWorld-style automatic door controller: opens closed doors when an authorized alive player
/// approaches within reach, keeps tracked open doors open while occupied, and closes them after their hold delay
/// elapses while respecting <see cref="DoorState.HoldOpen"/> (ADR-046 D4).
/// </summary>
internal sealed class DoorAutomationService
{
    private const float ApproachRadiusTiles = 1.25f;
    private const int MinAutoCloseTicks = 60;

    private readonly Dictionary<(int X, int Y), int> _openTimers = new();
    private readonly Dictionary<(int X, int Y), int> _suppressedTimers = new();
    private readonly List<(int X, int Y)> _keysScratch = new();

    /// <summary>Gets the number of doors currently tracked for automatic closing.</summary>
    public int TrackedOpenDoorCount => _openTimers.Count;

    /// <summary>Temporarily prevents auto-open on a door after a player manually closes it.</summary>
    public void SuppressAutoOpen(int tileX, int tileY, int ticks = MinAutoCloseTicks)
    {
        _ = _openTimers.Remove((tileX, tileY));
        _suppressedTimers[(tileX, tileY)] = Math.Max(1, ticks);
    }

    /// <summary>Advances automatic door open/close state by one fixed simulation tick.</summary>
    public void StepTick(
        BuildingGrid grid,
        ConstructionLedger ledger,
        IBuildPermissions permissions,
        StructureCatalog catalog,
        float tileSize,
        ReadOnlySpan<DoorActor> actors,
        Func<int, int, bool> isTileBlocked,
        Action<int, int, StructureTile> onDoorChanged)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(permissions);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(isTileBlocked);
        ArgumentNullException.ThrowIfNull(onDoorChanged);

        if (_suppressedTimers.Count > 0)
        {
            _keysScratch.Clear();
            foreach (KeyValuePair<(int X, int Y), int> kvp in _suppressedTimers)
            {
                _keysScratch.Add(kvp.Key);
            }

            for (int i = 0; i < _keysScratch.Count; i++)
            {
                (int sx, int sy) = _keysScratch[i];
                int rem = _suppressedTimers[(sx, sy)] - 1;
                if (rem <= 0)
                {
                    _ = _suppressedTimers.Remove((sx, sy));
                }
                else
                {
                    _suppressedTimers[(sx, sy)] = rem;
                }
            }
        }

        float maxDistSq = ApproachRadiusTiles * ApproachRadiusTiles;
        float invTile = 1f / tileSize;

        for (int a = 0; a < actors.Length; a++)
        {
            ref readonly DoorActor actor = ref actors[a];
            float actorTileX = actor.WorldX * invTile;
            float actorTileY = actor.WorldY * invTile;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int tx = actor.TileX + dx;
                    int ty = actor.TileY + dy;
                    float distX = tx + 0.5f - actorTileX;
                    float distY = ty + 0.5f - actorTileY;
                    if ((distX * distX) + (distY * distY) > maxDistSq)
                    {
                        continue;
                    }

                    if (!grid.TryGetStructure(tx, ty, out StructureTile door) || door.Category != StructureCategory.Door)
                    {
                        continue;
                    }

                    if (!CanActorPassDoor(ledger, permissions, actor.OwnerId, tx, ty))
                    {
                        continue;
                    }

                    int durationTicks = ResolveHoldTicks(catalog, door.Type);
                    if (door.DoorState == DoorState.Closed)
                    {
                        if (_suppressedTimers.ContainsKey((tx, ty)))
                        {
                            continue;
                        }

                        if (grid.SetDoorState(tx, ty, DoorState.Open, out StructureTile opened))
                        {
                            _openTimers[(tx, ty)] = durationTicks;
                            onDoorChanged(tx, ty, opened);
                        }
                    }
                    else if (door.DoorState == DoorState.Open)
                    {
                        _openTimers[(tx, ty)] = durationTicks;
                    }
                }
            }
        }

        if (_openTimers.Count == 0)
        {
            return;
        }

        _keysScratch.Clear();
        foreach (KeyValuePair<(int X, int Y), int> kvp in _openTimers)
        {
            _keysScratch.Add(kvp.Key);
        }

        for (int i = 0; i < _keysScratch.Count; i++)
        {
            (int tx, int ty) = _keysScratch[i];
            if (!grid.TryGetStructure(tx, ty, out StructureTile door) ||
                door.Category != StructureCategory.Door ||
                door.DoorState != DoorState.Open)
            {
                _ = _openTimers.Remove((tx, ty));
                continue;
            }

            if (isTileBlocked(tx, ty) || IsAnyAuthorizedActorNear(ledger, permissions, actors, tx, ty, invTile, maxDistSq))
            {
                _openTimers[(tx, ty)] = ResolveHoldTicks(catalog, door.Type);
                continue;
            }

            int remaining = _openTimers[(tx, ty)] - 1;
            if (remaining > 0)
            {
                _openTimers[(tx, ty)] = remaining;
                continue;
            }

            _ = _openTimers.Remove((tx, ty));
            if (grid.SetDoorState(tx, ty, DoorState.Closed, out StructureTile closed))
            {
                onDoorChanged(tx, ty, closed);
            }
        }
    }

    private static int ResolveHoldTicks(StructureCatalog catalog, StructureType type) =>
        catalog.TryGet(type, out StructureDefinition def)
            ? Math.Max(MinAutoCloseTicks, def.DoorOpenTicks * 4)
            : MinAutoCloseTicks;

    private static bool CanActorPassDoor(ConstructionLedger ledger, IBuildPermissions permissions, ulong actorOwnerId, int tx, int ty)
    {
        if (!ledger.TryGetRecord(tx, ty, out StructureRecord record) ||
            record.OwnerId == 0UL ||
            StructureOwners.IsFaction(record.OwnerId))
        {
            return true;
        }

        return permissions.CanModify(actorOwnerId, record.OwnerId);
    }

    private static bool IsAnyAuthorizedActorNear(
        ConstructionLedger ledger,
        IBuildPermissions permissions,
        ReadOnlySpan<DoorActor> actors,
        int tx,
        int ty,
        float invTile,
        float maxDistSq)
    {
        float cx = tx + 0.5f;
        float cy = ty + 0.5f;
        for (int i = 0; i < actors.Length; i++)
        {
            ref readonly DoorActor actor = ref actors[i];
            float dx = cx - (actor.WorldX * invTile);
            float dy = cy - (actor.WorldY * invTile);
            if ((dx * dx) + (dy * dy) <= maxDistSq && CanActorPassDoor(ledger, permissions, actor.OwnerId, tx, ty))
            {
                return true;
            }
        }

        return false;
    }
}
