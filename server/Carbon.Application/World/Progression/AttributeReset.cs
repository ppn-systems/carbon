// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Skills;
using Carbon.Simulation.World;
using System;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Replication;
using System.Numerics;
using System.Threading;

namespace Carbon.Application.World.Progression;

/// <summary>Gives a character their potential back for one reset elixir (ADR-081).</summary>
internal sealed class AttributeReset(
    Lock gate,
    PlayerRegistry players,
    WorldSimulation simulation,
    CharacterProgressionService progression,
    PlayerUpdateReplicator updates,
    CombatService combat,
    WorldTables tables,
    CodexDiscoveries codex,
    CharacterChanges changes,
    OutboundTickBuffer outbound)
{
    /// <summary>Resets every spent attribute point; takes the world lock.</summary>
    public OpStatus TryCharacterRespec(ulong connectionId)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            if (state.Progression.GetTotalSpentAttributePoints() == 0)
            {
                return OpStatus.Conflict;
            }

            ushort elixirSlot = ushort.MaxValue;
            uint elixirItemId = 0U;
            if (!state.IsCreative)
            {
                int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
                ushort held = state.Session.SelectedHotbarSlot;
                if (held < bagLimit && IsRespecElixirSlot(state.Inventory.GetSlot(held), out uint heldItemId))
                {
                    elixirSlot = held;
                    elixirItemId = heldItemId;
                }
                else
                {
                    for (ushort i = 0; i < bagLimit; i++)
                    {
                        if (IsRespecElixirSlot(state.Inventory.GetSlot(i), out uint candidateId))
                        {
                            elixirSlot = i;
                            elixirItemId = candidateId;
                            break;
                        }
                    }
                }

                if (elixirSlot == ushort.MaxValue)
                {
                    return OpStatus.NotFound;
                }
            }

            OpStatus resetStatus = progression.TryResetAttributes(state, out _);
            if (resetStatus != OpStatus.Ok)
            {
                return resetStatus;
            }

            if (!state.IsCreative)
            {
                _ = state.Inventory.TryConsumeOne(elixirSlot, out ItemSlot updatedSlot);
                codex.RecordItemDiscoveredLocked(state, elixirItemId);
                changes.MarkDirty(state, inventoryChanged: true);
                outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, elixirSlot, updatedSlot));
            }

            if (simulation.Entities.HasTransform(state.Entity))
            {
                Vector2 pos = simulation.Entities.GetTransform(state.Entity).Position;
                updates.StageEquipment(state, pos);
                combat.QueueSkillCast(pos, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)SkillCatalog.VitalSurgeId);
            }

            updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;

        bool IsRespecElixirSlot(in ItemSlot slot, out uint itemId)
        {
            itemId = slot.ItemId;
            return !slot.IsEmpty &&
                   slot.Quantity > 0 &&
                   tables.ItemRules.Items.TryGet(slot.ItemId, out ItemArchetype? def) &&
                   def.ResetsAttributes;
        }
    }
}
