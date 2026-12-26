// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using System;
using System.Collections.Generic;
using Carbon.Application.World.Replication.Messages;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Application.World.Replication;

/// <summary>
/// Double-buffered outbound replication queue (audit SOLID-1, extracted from <see cref="AuthoritativeWorld"/>). The tick
/// stages messages into <see cref="Pending"/> under the world lock; <see cref="Swap"/> hands them to the dispatch side,
/// and <see cref="Dispatch"/> sends them through the <see cref="WorldSinks"/> after the lock is released, in a
/// fixed order. No allocations in steady state.
/// </summary>
internal sealed class OutboundTickBuffer
{
    private OutboundBatch _pending = new();
    private OutboundBatch _dispatching = new();

    /// <summary>Gets the batch the current tick writes into (only under the world lock).</summary>
    public OutboundBatch Pending => _pending;

    /// <summary>Stages one slot change for each modified slot of a player. Call under the world lock.</summary>
    public void StageSlotChanges(ulong connectionId, List<(ushort SlotIndex, ItemSlot Slot)> slots)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            (ushort index, ItemSlot slot) = slots[i];
            _pending.SlotChanges.Add(new OutboundSlotChange(connectionId, index, slot));
        }
    }

    /// <summary>Hands the staged batch to the dispatch side and starts an empty one. Call under the world lock.</summary>
    public void Swap()
    {
        (_pending, _dispatching) = (_dispatching, _pending);
        _pending.Clear();
    }

    /// <summary>Sends the swapped batch through <paramref name="sinks"/>, then clears it. Call after the world lock is released.</summary>
    public void Dispatch(WorldSinks sinks)
    {
        ArgumentNullException.ThrowIfNull(sinks);
        OutboundBatch batch = _dispatching;

        for (int i = 0; i < batch.Spawns.Count; i++)
        {
            OutboundSpawn item = batch.Spawns[i];
            EntitySpawnSnapshot snap = item.Snapshot;
            sinks.Entities.SendEntitySpawn(item.ConnectionId, in snap);
        }

        Span<ulong> recipientsSpan = CollectionsMarshal.AsSpan(batch.Recipients);
        // Casts go before the hits they caused, so a client knows the swing was seen before its hit arrives.
        for (int i = 0; i < batch.SkillCasts.Count; i++)
        {
            OutboundSkillCast cast = batch.SkillCasts[i];
            sinks.Combat.SendSkillCastBroadcast(
                recipientsSpan.Slice(cast.RecipientsOffset, cast.RecipientsCount),
                cast.CasterNetworkId,
                cast.AbilitySlot,
                cast.AimX,
                cast.AimY,
                cast.SkillRank);
        }

        for (int i = 0; i < batch.PlayerActs.Count; i++)
        {
            OutboundPlayerAct act = batch.PlayerActs[i];
            sinks.Combat.SendPlayerActed(
                recipientsSpan.Slice(act.RecipientsOffset, act.RecipientsCount),
                act.NetworkId,
                act.Act,
                act.ItemId,
                act.AimX,
                act.AimY);
        }

        // Dispatch combat hits before despawns/deltas so a killing blow updates or removes the defender on clients
        // before TCP EntityDespawn arrives, preserving moving monster death animations and hit coordinates.
        for (int i = 0; i < batch.CombatHits.Count; i++)
        {
            OutboundCombatHit hit = batch.CombatHits[i];
            sinks.Combat.SendCombatHit(
                recipientsSpan.Slice(hit.RecipientsOffset, hit.RecipientsCount),
                hit.AttackerNetworkId,
                hit.DefenderNetworkId,
                hit.Damage,
                hit.RemainingHealth,
                hit.IsCritical,
                hit.IsKilled,
                hit.StatusEffectId,
                hit.StatusEffectLevel);
        }

        for (int i = 0; i < batch.Despawns.Count; i++)
        {
            OutboundDespawn item = batch.Despawns[i];
            sinks.Entities.SendEntityDespawn(item.ConnectionId, item.NetworkId);
        }

        Span<EntityDeltaEntry> deltaSpan = CollectionsMarshal.AsSpan(batch.DeltaEntries);
        for (int i = 0; i < batch.Deltas.Count; i++)
        {
            OutboundDelta item = batch.Deltas[i];
            sinks.Entities.SendEntityDeltaBatch(
                item.ConnectionId,
                item.ServerTick,
                item.LastClientTick,
                item.SelfX,
                item.SelfY,
                deltaSpan.Slice(item.Offset, item.Count));
        }

        for (int i = 0; i < batch.SlotChanges.Count; i++)
        {
            OutboundSlotChange change = batch.SlotChanges[i];
            ItemSlot slotCopy = change.Slot;
            sinks.Players.SendInventorySlotChanged(
                change.ConnectionId,
                change.SlotIndex,
                slotCopy.ItemId,
                slotCopy.Quantity,
                slotCopy.Durability,
                ItemEnhancementPolicy.GetUpgradeLevel(in slotCopy),
                slotCopy.FreshnessSeconds,
                slotCopy.Enchantments.PackedLines,
                slotCopy.Enchantments.AppliedCount,
                slotCopy.Sockets.Packed);
        }

        // After the slot changes, so the client already holds the emptied slot when it shows the break (ADR-035).
        for (int i = 0; i < batch.TreasureStatuses.Count; i++)
        {
            OutboundTreasureStatus status = batch.TreasureStatuses[i];
            sinks.Treasure.SendTreasureStatus(status.ConnectionId, status.Event, status.Tier, status.CentreX, status.CentreY, status.RadiusTiles);
        }

        for (int i = 0; i < batch.DefenceStatuses.Count; i++)
        {
            OutboundDefenceStatus defence = batch.DefenceStatuses[i];
            sinks.Defences.SendDefenceStatus(defence.ConnectionId, defence.Status);
        }

        for (int i = 0; i < batch.QuestStatuses.Count; i++)
        {
            OutboundQuestStatus quest = batch.QuestStatuses[i];
            sinks.Quests.SendQuestStatus(quest.ConnectionId, quest.Quest);
        }

        for (int i = 0; i < batch.FishingStatuses.Count; i++)
        {
            OutboundFishingStatus status = batch.FishingStatuses[i];
            sinks.Fishing.SendFishingStatus(status.ConnectionId, status.Phase, status.TileX, status.TileY, status.ItemId);
        }

        for (int i = 0; i < batch.AnglersSeen.Count; i++)
        {
            OutboundAnglerSeen seen = batch.AnglersSeen[i];
            sinks.Fishing.SendAnglerSeen(
                recipientsSpan.Slice(seen.RecipientsOffset, seen.RecipientsCount), seen.NetworkId, seen.Cast, seen.TileX, seen.TileY, seen.ItemId);
        }

        for (int i = 0; i < batch.RiftStatuses.Count; i++)
        {
            (ulong connectionId, RiftStatusSnapshot status) = batch.RiftStatuses[i];
            sinks.Rifts.SendRiftStatus(connectionId, in status);
        }

        for (int i = 0; i < batch.TowerStatuses.Count; i++)
        {
            (ulong connectionId, TowerStatusSnapshot status) = batch.TowerStatuses[i];
            sinks.Towers.SendTowerStatus(connectionId, in status);
        }

        for (int i = 0; i < batch.WorldBossStatuses.Count; i++)
        {
            OutboundWorldBossStatus boss = batch.WorldBossStatuses[i];
            WorldBossStatusSnapshot snapshot = boss.Status;
            sinks.WorldBoss.SendWorldBossStatus(boss.ConnectionId, in snapshot);
        }

        for (int i = 0; i < batch.SeasonStatuses.Count; i++)
        {
            OutboundSeasonStatus status = batch.SeasonStatuses[i];
            sinks.Seasons.SendSeasonStatus(status.ConnectionId, status.Season, status.EndsAtUnixSeconds);
        }

        for (int i = 0; i < batch.ShrineStatuses.Count; i++)
        {
            OutboundShrineStatus shrine = batch.ShrineStatuses[i];
            sinks.Shrines.SendShrineStatus(shrine.ConnectionId, shrine.Phase, shrine.BlessingId, shrine.TileXs, shrine.TileYs);
        }

        for (int i = 0; i < batch.LightningWarnings.Count; i++)
        {
            OutboundLightningWarning warning = batch.LightningWarnings[i];
            sinks.Lightning.SendLightningWarning(warning.ConnectionId, warning.X, warning.Y, warning.StrikeTick);
        }

        for (int i = 0; i < batch.DurabilityAlerts.Count; i++)
        {
            OutboundDurabilityAlert alert = batch.DurabilityAlerts[i];
            sinks.Players.SendItemDurabilityAlert(alert.ConnectionId, alert.Kind, alert.ItemId, alert.UpgradeLevel);
        }

        for (int i = 0; i < batch.PropChanges.Count; i++)
        {
            OutboundPropChange prop = batch.PropChanges[i];
            sinks.Mutations.SendPropChanged(
                recipientsSpan.Slice(prop.RecipientsOffset, prop.RecipientsCount),
                prop.TileX,
                prop.TileY,
                prop.Durability,
                prop.IsDestroyed,
                (byte)prop.GrowthStage);
        }

        for (int i = 0; i < batch.StructureChanges.Count; i++)
        {
            OutboundStructureChange st = batch.StructureChanges[i];
            sinks.Mutations.SendStructureChanged(
                recipientsSpan.Slice(st.RecipientsOffset, st.RecipientsCount),
                st.TileX,
                st.TileY,
                st.StructureType,
                st.DoorState,
                st.IsDamaged,
                st.NoRoof);
        }

        for (int i = 0; i < batch.BuildRefusals.Count; i++)
        {
            sinks.Mutations.SendBuildRefusal(batch.BuildRefusals[i].ConnectionId, batch.BuildRefusals[i].Status);
        }

        for (int i = 0; i < batch.FarmPlots.Count; i++)
        {
            OutboundFarmPlot farm = batch.FarmPlots[i];
            sinks.Mutations.SendFarmPlot(recipientsSpan.Slice(farm.RecipientsOffset, farm.RecipientsCount), farm.Plot);
        }

        for (int i = 0; i < batch.EquipmentChanges.Count; i++)
        {
            OutboundEquipmentChange eq = batch.EquipmentChanges[i];
            sinks.Entities.SendEntityEquipmentChanged(
                recipientsSpan.Slice(eq.RecipientsOffset, eq.RecipientsCount),
                eq.NetworkId,
                eq.HeadId,
                eq.ChestId,
                eq.LegsId,
                eq.FeetId,
                eq.WeaponId,
                eq.WeaponUpgrade,
                eq.Power,
                eq.MaxHealth,
                eq.WeaponEnchantLines,
                eq.ArmorFx);
        }

        Span<CooldownEntry> cooldownSpan = CollectionsMarshal.AsSpan(batch.CooldownEntries);
        for (int i = 0; i < batch.StatsSyncs.Count; i++)
        {
            OutboundStatsSync sync = batch.StatsSyncs[i];
            PlayerStatsSnapshot statsSnap = sync.Snapshot;
            sinks.Players.SendPlayerStatsSync(sync.ConnectionId, in statsSnap, cooldownSpan.Slice(sync.CooldownOffset, sync.CooldownCount));
        }

        for (int i = 0; i < batch.StaminaStatuses.Count; i++)
        {
            OutboundStaminaStatus stamina = batch.StaminaStatuses[i];
            sinks.Players.SendStaminaStatus(stamina.ConnectionId, stamina.Exhausted, stamina.RefusalCount);
        }

        for (int i = 0; i < batch.WalletSyncs.Count; i++)
        {
            OutboundWalletSync wallet = batch.WalletSyncs[i];
            sinks.Commerce.SendWalletSync(wallet.ConnectionId, wallet.Gold, wallet.Diamonds, wallet.Sequence);
        }

        for (int i = 0; i < batch.EnvironmentSyncs.Count; i++)
        {
            (ulong connId, WorldEnvironmentSnapshot env) = batch.EnvironmentSyncs[i];
            sinks.Environment.SendWorldEnvironment(connId, in env);
        }

        Span<StatusEffectEntry> statusSpan = CollectionsMarshal.AsSpan(batch.StatusEntries);
        for (int i = 0; i < batch.StatusSyncs.Count; i++)
        {
            OutboundStatusSync status = batch.StatusSyncs[i];
            sinks.Statuses.SendStatusEffects(status.ConnectionId, statusSpan.Slice(status.Offset, status.Count));
        }

        for (int i = 0; i < batch.OxygenSyncs.Count; i++)
        {
            OutboundOxygenSync oxygen = batch.OxygenSyncs[i];
            PlayerOxygenSnapshot snapshot = oxygen.Oxygen;
            sinks.Players.SendPlayerOxygen(oxygen.ConnectionId, in snapshot);
        }

        // After the slot changes, so a window that just took ingots already holds them in the bag (ADR-053).
        for (int i = 0; i < batch.FurnaceStatuses.Count; i++)
        {
            OutboundFurnaceStatus furnace = batch.FurnaceStatuses[i];
            FurnaceStatusSnapshot snapshot = furnace.Status;
            sinks.Furnaces.SendFurnaceStatus(furnace.ConnectionId, in snapshot);
        }

        // After the slot changes, so a window that just moved items already shows the updated bag (ADR-072).
        for (int i = 0; i < batch.ChestStatuses.Count; i++)
        {
            OutboundChestStatus chest = batch.ChestStatuses[i];
            ChestStatusSnapshot snapshot = chest.Status;
            sinks.Chests.SendChestStatus(chest.ConnectionId, in snapshot);
        }

        for (int i = 0; i < batch.QuickStacks.Count; i++)
        {
            sinks.Chests.SendQuickStack(batch.QuickStacks[i].ConnectionId, batch.QuickStacks[i].Moved);
        }

        for (int i = 0; i < batch.NearbyStorages.Count; i++)
        {
            OutboundNearbyStorage storage = batch.NearbyStorages[i];
            sinks.Chests.SendNearbyStorage(storage.ConnectionId, storage.ItemIds, storage.Totals);
        }

        // After the slot changes and wallet syncs, so a completed trade window closes over the bag it filled (ADR-059).
        for (int i = 0; i < batch.PetStatuses.Count; i++)
        {
            OutboundPetStatus pet = batch.PetStatuses[i];
            PetStatusSnapshot petStatus = pet.Status;
            sinks.Pets.SendPetStatus(pet.ConnectionId, in petStatus);
        }

        for (int i = 0; i < batch.DuelStatuses.Count; i++)
        {
            OutboundDuelStatus duel = batch.DuelStatuses[i];
            DuelStatusSnapshot snapshot = duel.Status;
            sinks.Duels.SendDuelStatus(duel.ConnectionId, in snapshot);
        }

        for (int i = 0; i < batch.GuildWarStatuses.Count; i++)
        {
            OutboundGuildWarStatus war = batch.GuildWarStatuses[i];
            GuildWarStatusSnapshot snapshot = war.Status;
            sinks.GuildWars.SendGuildWarStatus(war.ConnectionId, in snapshot);
        }

        for (int i = 0; i < batch.PlayerTradeInvites.Count; i++)
        {
            OutboundPlayerTradeInvite invite = batch.PlayerTradeInvites[i];
            PlayerTradeInviteSnapshot snapshot = invite.Invite;
            sinks.Trades.SendPlayerTradeInvite(invite.ConnectionId, in snapshot);
        }

        for (int i = 0; i < batch.PlayerTradeStatuses.Count; i++)
        {
            OutboundPlayerTradeStatus trade = batch.PlayerTradeStatuses[i];
            PlayerTradeStatusSnapshot snapshot = trade.Status;
            sinks.Trades.SendPlayerTradeStatus(trade.ConnectionId, in snapshot);
        }

        for (int i = 0; i < batch.TraderStocks.Count; i++)
        {
            OutboundTraderStock trader = batch.TraderStocks[i];
            TraderStockSnapshot snapshot = new(
                trader.TraderNetworkId,
                trader.Kind,
                trader.Epoch,
                trader.SecondsUntilRestock,
                batch.TraderItemIds.Slice(trader.OfferOffset, trader.OfferCount),
                batch.TraderUnitPrices.Slice(trader.OfferOffset, trader.OfferCount),
                batch.TraderStocked.Slice(trader.OfferOffset, trader.OfferCount),
                batch.TraderRemaining.Slice(trader.OfferOffset, trader.OfferCount),
                batch.TraderSellItemIds.Slice(trader.SellOffset, trader.SellCount),
                batch.TraderSellPrices.Slice(trader.SellOffset, trader.SellCount),
                trader.CanRepair,
                trader.Currency);
            sinks.Commerce.SendTraderStock(trader.ConnectionId, in snapshot);
        }

        for (int i = 0; i < batch.ActionRefusals.Count; i++)
        {
            OutboundActionRefusal refusal = batch.ActionRefusals[i];
            sinks.Players.SendActionRefused(refusal.ConnectionId, refusal.RequestOpCode, refusal.Status);
        }

        for (int i = 0; i < batch.PlayerDeaths.Count; i++)
        {
            OutboundPlayerDeath outbound = batch.PlayerDeaths[i];
            PlayerDeathSnapshot death = outbound.Death;
            sinks.Players.SendPlayerDeath(outbound.ConnectionId, in death);
        }

        for (int i = 0; i < batch.EnhancementAnnouncements.Count; i++)
        {
            OutboundEnhancementAnnouncement notice = batch.EnhancementAnnouncements[i];
            sinks.Commerce.SendEnhancementAnnouncement(
                recipientsSpan.Slice(notice.RecipientsOffset, notice.RecipientsCount),
                notice.PlayerName,
                notice.ItemId,
                notice.Outcome,
                notice.Level);
        }

        for (int i = 0; i < batch.SystemNotices.Count; i++)
        {
            OutboundSystemNotice notice = batch.SystemNotices[i];
            sinks.Chat.SendSystemNotice(
                recipientsSpan.Slice(notice.RecipientsOffset, notice.RecipientsCount),
                notice.Kind,
                notice.Args,
                0U,
                notice.ServerTick);
        }

        for (int i = 0; i < batch.AttackPhases.Count; i++)
        {
            OutboundAttackPhase phase = batch.AttackPhases[i];
            AttackPhaseSnapshot snapshot = phase.Snapshot;
            sinks.Combat.SendEntityAttackPhase(recipientsSpan.Slice(phase.RecipientsOffset, phase.RecipientsCount), in snapshot);
        }

        for (int i = 0; i < batch.ConstructionChanges.Count; i++)
        {
            OutboundConstructionChange cc = batch.ConstructionChanges[i];
            sinks.Mutations.SendConstructionChanged(
                recipientsSpan.Slice(cc.RecipientsOffset, cc.RecipientsCount),
                cc.TileX,
                cc.TileY,
                cc.StructureType,
                cc.Rotation,
                cc.Stage,
                cc.Size,
                cc.Progress,
                cc.IsDeconstruction);
        }

        for (int i = 0; i < batch.CodexProgresses.Count; i++)
        {
            OutboundCodexProgress progress = batch.CodexProgresses[i];
            sinks.Codex.SendCodexProgress(
                progress.ConnectionId,
                progress.Kind,
                progress.TargetId,
                progress.NewCount,
                progress.UnlockedDropItemIds);
        }

        for (int i = 0; i < batch.CodexStatuses.Count; i++)
        {
            (ulong connId, Carbon.Abstractions.World.Codex.WorldCodexOutcome codexSnapshot) = batch.CodexStatuses[i];
            sinks.Codex.SendCodexStatus(connId, in codexSnapshot);
        }

        batch.Clear();
    }
}
