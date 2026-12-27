// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Players;
using Carbon.Progression.Quests;
using Carbon.Application.World.Treasure;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Fishing;

/// <summary>A reel in time: the fish, what it counts for, the map it may bring up and the wear on the rod.</summary>
internal sealed class FishLanding(
    BitingFish biting, CatchBag bag, PlayerDeeds deeds, MapSources maps, EquipmentWearService toolWear, FishingLines lines)
{
    public void LandLocked(PlayerState state)
    {
        FishingLine line = state.Fishing;
        uint fishId = biting.RollLocked(state);
        if (fishId == 0U)
        {
            lines.EndLocked(state, FishingPhase.Cancelled);
            return;
        }

        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);
        bag.StowLocked(state, fishId, line.Still.Origin);
        deeds.RecordDeed(state, AchievementDeed.FishCaught, fishId);
        deeds.RecordQuestDeed(state, PlayerDeed.Fish, fishId);
        maps.TryFishUpMapLocked(state, line.Still.Origin);

        ItemSlot held = state.Inventory.GetSlot(line.Slot);
        if (!state.IsCreative)
        {
            _ = toolWear.WearActiveTool(state, in held, 1f, out _);
        }

        bag.CommitLocked(state, before);
        lines.EndLocked(state, FishingPhase.Caught, fishId);
    }
}
