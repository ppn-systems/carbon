// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Grounds;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Farming;

namespace Carbon.Application.World.Construction.Placement;

/// <summary>What bars a new piece beside the placement rules: a raid's locked tiles and the farm's say on a plot.</summary>
internal sealed class PlacementGates(
    DefenceGrounds grounds,
    StructureCatalog catalog,
    Func<ulong, StructureKind, int, int, BuildOutcomeCode> plotGate)
{
    /// <summary>Gets whether a tile the piece would cover is locked by a battle.</summary>
    public bool IsLocked(int tileX, int tileY, StructureKind type, StructureRotation rotation)
    {
        if (!grounds.HasLocks || !catalog.TryGet(type, out StructureDefinition definition))
        {
            return false;
        }

        (int width, int height) = definition.GetFootprint(rotation);
        foreach ((int x, int y) in new Footprint(tileX, tileY, width, height))
        {
            if (grounds.IsLocked(x, y))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets why no new plot or sprinkler may go up there, or <see cref="BuildOutcomeCode.Ok"/> (ADR-103 D1).</summary>
    public BuildOutcomeCode JudgePlot(ulong ownerId, StructureKind type, int tileX, int tileY) =>
        FarmingRules.IsFarmStructure(type) ? plotGate(ownerId, type, tileX, tileY) : BuildOutcomeCode.Ok;
}
