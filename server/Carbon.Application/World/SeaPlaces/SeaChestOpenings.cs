// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Storage;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.SeaPlaces;

/// <summary>
/// Announces the deed of opening a sea chest that the fall of its guards filled (ADR-223 D10). One filling counts once for
/// a player; which fillings have counted is kept while the world runs. Call under the world lock, once the right to open
/// the chest is established: a sea chest is only open after its guards fell.
/// </summary>
internal sealed class SeaChestOpenings(ChestHalvesReader halves, PlayerDeeds deeds)
{
    // The fill time of the chest that last counted for a character.
    private readonly Dictionary<(Guid Character, long Tile), long> _counted = [];

    public void OnOpenedLocked(PlayerState state, int tileX, int tileY)
    {
        if (!halves.TryGetChest(tileX, tileY, out StructureTile structure) || structure.Type != StructureKind.SeaChest ||
            !halves.TryGetContents(tileX, tileY, out ChestState? chest) || chest!.FilledAtUnixMs == 0L)
        {
            return;
        }

        (Guid, long) key = (state.SourceCharacter.Id, TileKey.Pack(tileX, tileY));
        if (_counted.TryGetValue(key, out long filledAt) && filledAt == chest.FilledAtUnixMs)
        {
            return;
        }

        // Only a filling that moved a quest is remembered: one opened before the quest was taken still counts.
        CharacterQuest before = state.Quest;
        deeds.RecordQuestDeed(state, PlayerDeed.SeaChest, 0U);
        if (state.Quest != before)
        {
            _counted[key] = chest.FilledAtUnixMs;
        }
    }
}
