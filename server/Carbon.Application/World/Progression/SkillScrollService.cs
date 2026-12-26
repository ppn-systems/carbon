// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Skills;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Progression;

/// <summary>
/// Learns the next rank of a skill from its scrolls: those in the hand go first, then those of the lowest slot. It takes
/// nothing and starts no cooldown when it refuses. Called only under the world lock.
/// </summary>
internal sealed class SkillScrollService(
    WorldTables tables,
    CharacterProgressionService progression,
    IWornGear gear,
    HeldItemUse held,
    CombatService combat,
    WorldSimulation simulation,
    BagReplicator replicator)
{
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly CharacterProgressionService _progression = progression ?? throw new ArgumentNullException(nameof(progression));
    private readonly IWornGear _gear = gear ?? throw new ArgumentNullException(nameof(gear));
    private readonly HeldItemUse _held = held ?? throw new ArgumentNullException(nameof(held));
    private readonly CombatService _combat = combat ?? throw new ArgumentNullException(nameof(combat));
    private readonly WorldSimulation _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
    private readonly BagReplicator _replicator = replicator ?? throw new ArgumentNullException(nameof(replicator));

    /// <summary>Returns whether the rank was learned.</summary>
    public bool TryLearn(PlayerState state, ItemArchetype scroll)
    {
        ushort skillId = scroll.UnlocksSkillId;
        if (skillId == 0 ||
            (state.Progression.IsTrainingSkill && state.Progression.TrainingSkillId == skillId) ||
            !_tables.Skills.TryGet(skillId, out SkillDefinition? skill) ||
            !skill.IsAllowedForRace(state.SourceCharacter.Look.RaceId))
        {
            return false;
        }

        byte rank = state.Progression.GetSkillRank(skillId);
        SkillRankCheck next = SkillRankRequirement.Check(_progression.Config.SkillTraining, skill, rank, state.Power, state.IsCreative);
        if (next.Verdict != SkillRankVerdict.Met || (!state.IsCreative && !this.TryTake(state, scroll.Id, next.ScrollCount)))
        {
            return false;
        }

        state.Progression.SetSkillRank(skillId, next.NextRank);
        if (rank == 0 && !skill.IsPassive)
        {
            _ = state.Progression.TryAutoAssignSkill(skillId);
        }

        _gear.RecomputeDerivedStats(state);
        state.IsStatsDirty = true;
        _held.Used(state, scroll.Id, inventoryChanged: !state.IsCreative);

        if (_simulation.Entities.HasTransform(state.Entity))
        {
            Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
            _combat.QueueSkillCast(position, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)skillId, skillRank: next.NextRank);
        }

        return true;
    }

    // All or nothing: nothing is taken unless the bag holds as many as the rank asks.
    private bool TryTake(PlayerState state, uint itemId, int count)
    {
        int bag = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        int available = 0;
        for (int i = 0; i < bag; i++)
        {
            ItemSlot slot = state.Inventory.GetSlot(i);
            if (!slot.IsEmpty && slot.ItemId == itemId)
            {
                available += slot.Quantity;
            }
        }

        if (available < count)
        {
            return false;
        }

        ushort inHand = state.Session.SelectedHotbarSlot;
        int remaining = count;
        if (inHand < bag)
        {
            remaining -= this.TakeFrom(state, inHand, itemId, remaining);
        }

        for (ushort i = 0; i < bag && remaining > 0; i++)
        {
            if (i != inHand)
            {
                remaining -= this.TakeFrom(state, i, itemId, remaining);
            }
        }

        return true;
    }

    private int TakeFrom(PlayerState state, ushort slotIndex, uint itemId, int needed)
    {
        ItemSlot slot = state.Inventory.GetSlot(slotIndex);
        if (slot.IsEmpty || slot.ItemId != itemId || needed <= 0)
        {
            return 0;
        }

        int take = Math.Min(needed, slot.Quantity);
        int left = slot.Quantity - take;
        ItemSlot updated = left > 0 ? slot with { Quantity = left } : ItemSlot.Empty;
        state.Inventory.SetSlot(slotIndex, in updated);
        _replicator.StageSlot(state, slotIndex);
        return take;
    }
}
