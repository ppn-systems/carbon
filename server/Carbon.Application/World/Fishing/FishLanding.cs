// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Treasure.Maps;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Items.Containers;
using Carbon.Progression.Quests;
using Carbon.Simulation.Fishing;

namespace Carbon.Application.World.Fishing;

/// <summary>
/// A line brought in with something on it: what goes to the bag and the wear on the rod. A fish also counts for deeds and
/// records and may bring up a map; rubbish counts for nothing (ADR-209 D7).
/// </summary>
internal sealed class FishLanding(
    CatchBag bag, CodexDiscoveries codex, PlayerDeeds deeds, MapSources maps, EquipmentWearService toolWear, FishingLines lines)
{
    public void LandLocked(PlayerState state)
    {
        FishingLine line = state.Fishing;
        FishFight fight = line.Fight!;
        uint fishId = fight.FishId;
        bool perfect = fight.State.IsPerfect;
        FishSize size = FishSizes.Raised(fight.Size, perfect);

        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);
        bag.StowLocked(state, fishId, FishSizes.Pieces(size), line.Still.Origin);
        bool record = codex.RecordFishLocked(state, fishId, fight.Grams);
        deeds.RecordDeed(state, AchievementDeed.FishCaught, fishId);
        deeds.RecordQuestDeed(state, PlayerDeed.Fish, fishId);
        maps.TryFishUpMapLocked(state, line.Still.Origin);
        this.WearLocked(state, line.Slot);

        bag.CommitLocked(state, before);
        lines.EndLocked(state, FishingPhase.Caught, new CatchReport(fishId, perfect, fight.Grams, size, record));
    }

    /// <summary>Brings up rubbish, which did not fight.</summary>
    public void LandRubbishLocked(PlayerState state, uint itemId)
    {
        FishingLine line = state.Fishing;
        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);
        bag.StowLocked(state, itemId, 1, line.Still.Origin);
        this.WearLocked(state, line.Slot);

        bag.CommitLocked(state, before);
        lines.EndLocked(state, FishingPhase.Caught, new CatchReport(itemId, false, 0U, FishSize.None, false));
    }

    private void WearLocked(PlayerState state, byte slot)
    {
        ItemSlot held = state.Inventory.GetSlot(slot);
        if (!state.IsCreative)
        {
            _ = toolWear.WearActiveTool(state, in held, 1f, out _);
        }
    }
}
