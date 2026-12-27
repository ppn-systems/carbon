// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Quests;

/// <summary>
/// What the character has done before a quest is taken and the world still shows: a structure of its own, a biome in its
/// Codex. Call under the world lock.
/// </summary>
internal sealed class QuestHeadStart(ChunkWorld2D chunkWorld, RecordBook records)
{
    /// <summary>Whether the goal is done already.</summary>
    public bool IsDone(PlayerState state, QuestGoalKind kind, uint target) =>
        (kind == QuestGoalKind.Build && this.HasBuilt(state, (StructureKind)target)) ||
        (kind == QuestGoalKind.Reach && HasReached(state, (BiomeKind)target));

    // A finished structure of the kind that this character owns, among the chunks in memory.
    private bool HasBuilt(PlayerState state, StructureKind kind)
    {
        ulong owner = StructureOwners.OwnerIdOf(state.SourceCharacter.Id);
        foreach (KeyValuePair<(int X, int Y), StructureTile> placed in chunkWorld.Buildings.PlacedStructures)
        {
            if (placed.Value.Type == kind && records.IsOwnedBy(placed.Key.X, placed.Key.Y, owner))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasReached(PlayerState state, BiomeKind biome) =>
        (byte)biome < 32 && ((state.Codex.DiscoveredBiomeMask & (1u << (byte)biome)) != 0U);
}
