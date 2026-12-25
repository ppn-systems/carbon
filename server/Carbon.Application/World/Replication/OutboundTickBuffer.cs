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
/// and <see cref="Dispatch"/> sends them through <see cref="IWorldOutboundSink"/> after the lock is released, in a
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

    /// <summary>Sends the swapped batch through <paramref name="sink"/>, then clears it. Call after the world lock is released.</summary>
    public void Dispatch(IWorldOutboundSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        OutboundBatch batch = _dispatching;

        for (int i = 0; i < batch.Spawns.Count; i++)
        {
            OutboundSpawn item = batch.Spawns[i];
            EntitySpawnSnapshot snap = item.Snapshot;
            sink.SendEntitySpawn(item.ConnectionId, in snap);
        }

        Span<ulong> recipientsSpan = CollectionsMarshal.AsSpan(batch.Recipients);
        // Casts go before the hits they caused, so a client knows the swing was seen before its hit arrives.
        for (int i = 0; i < batch.SkillCasts.Count; i++)
        {
            OutboundSkillCast cast = batch.SkillCasts[i];
            sink.SendSkillCastBroadcast(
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
            sink.SendPlayerActed(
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
            sink.SendCombatHit(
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
            sink.SendEntityDespawn(item.ConnectionId, item.NetworkId);
        }

        Span<EntityDeltaEntry> deltaSpan = CollectionsMarshal.AsSpan(batch.DeltaEntries);
        for (int i = 0; i < batch.Deltas.Count; i++)
        {
            OutboundDelta item = batch.Deltas[i];
            sink.SendEntityDeltaBatch(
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
            sink.SendInventorySlotChanged(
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
            sink.SendTreasureStatus(status.ConnectionId, status.Event, status.Tier, status.CentreX, status.CentreY, status.RadiusTiles);
        }

        for (int i = 0; i < batch.DefenceStatuses.Count; i++)
        {
            OutboundDefenceStatus defence = batch.DefenceStatuses[i];
            sink.SendDefenceStatus(defence.ConnectionId, defence.Status);
        }

        for (int i = 0; i < batch.QuestStatuses.Count; i++)
        {
            OutboundQuestStatus quest = batch.QuestStatuses[i];
            sink.SendQuestStatus(quest.ConnectionId, quest.Quest);
        }

        for (int i = 0; i < batch.FishingStatuses.Count; i++)
        {
            OutboundFishingStatus status = batch.FishingStatuses[i];
            sink.SendFishingStatus(status.ConnectionId, status.Phase, status.TileX, status.TileY, status.ItemId);
        }

        for (int i = 0; i < batch.RiftStatuses.Count; i++)
        {
            (ulong connectionId, RiftStatusSnapshot status) = batch.RiftStatuses[i];
            sink.SendRiftStatus(connectionId, in status);
        }

        for (int i = 0; i < batch.TowerStatuses.Count; i++)
        {
            (ulong connectionId, TowerStatusSnapshot status) = batch.TowerStatuses[i];
            sink.SendTowerStatus(connectionId, in status);
        }

        for (int i = 0; i < batch.WorldBossStatuses.Count; i++)
        {
            OutboundWorldBossStatus boss = batch.WorldBossStatuses[i];
            WorldBossStatusSnapshot snapshot = boss.Status;
            sink.SendWorldBossStatus(boss.ConnectionId, in snapshot);
        }

        for (int i = 0; i < batch.SeasonStatuses.Count; i++)
        {
            OutboundSeasonStatus status = batch.SeasonStatuses[i];
            sink.SendSeasonStatus(status.ConnectionId, status.Season, status.EndsAtUnixSeconds);
        }

        for (int i = 0; i < batch.ShrineStatuses.Count; i++)
        {
            OutboundShrineStatus shrine = batch.ShrineStatuses[i];
            sink.SendShrineStatus(shrine.ConnectionId, shrine.Phase, shrine.BlessingId, shrine.TileXs, shrine.TileYs);
        }

        for (int i = 0; i < batch.LightningWarnings.Count; i++)
        {
            OutboundLightningWarning warning = batch.LightningWarnings[i];
            sink.SendLightningWarning(warning.ConnectionId, warning.X, warning.Y, warning.StrikeTick);
        }

        for (int i = 0; i < batch.DurabilityAlerts.Count; i++)
        {
            OutboundDurabilityAlert alert = batch.DurabilityAlerts[i];
            sink.SendItemDurabilityAlert(alert.ConnectionId, alert.Kind, alert.ItemId, alert.UpgradeLevel);
        }

        for (int i = 0; i < batch.PropChanges.Count; i++)
        {
            OutboundPropChange prop = batch.PropChanges[i];
            sink.SendPropChanged(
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
            sink.SendStructureChanged(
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
            sink.SendBuildRefusal(batch.BuildRefusals[i].ConnectionId, batch.BuildRefusals[i].Status);
        }

        for (int i = 0; i < batch.FarmPlots.Count; i++)
        {
            OutboundFarmPlot farm = batch.FarmPlots[i];
            sink.SendFarmPlot(recipientsSpan.Slice(farm.RecipientsOffset, farm.RecipientsCount), farm.Plot);
        }

        for (int i = 0; i < batch.EquipmentChanges.Count; i++)
        {
            OutboundEquipmentChange eq = batch.EquipmentChanges[i];
            sink.SendEntityEquipmentChanged(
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
            sink.SendPlayerStatsSync(sync.ConnectionId, in statsSnap, cooldownSpan.Slice(sync.CooldownOffset, sync.CooldownCount));
        }

        for (int i = 0; i < batch.StaminaStatuses.Count; i++)
        {
            OutboundStaminaStatus stamina = batch.StaminaStatuses[i];
            sink.SendStaminaStatus(stamina.ConnectionId, stamina.Exhausted, stamina.RefusalCount);
        }

        for (int i = 0; i < batch.WalletSyncs.Count; i++)
        {
            OutboundWalletSync wallet = batch.WalletSyncs[i];
            sink.SendWalletSync(wallet.ConnectionId, wallet.Gold, wallet.Diamonds, wallet.Sequence);
        }

        for (int i = 0; i < batch.EnvironmentSyncs.Count; i++)
        {
            (ulong connId, WorldEnvironmentSnapshot env) = batch.EnvironmentSyncs[i];
            sink.SendWorldEnvironment(connId, in env);
        }

        Span<StatusEffectEntry> statusSpan = CollectionsMarshal.AsSpan(batch.StatusEntries);
        for (int i = 0; i < batch.StatusSyncs.Count; i++)
        {
            OutboundStatusSync status = batch.StatusSyncs[i];
            sink.SendStatusEffects(status.ConnectionId, statusSpan.Slice(status.Offset, status.Count));
        }

        for (int i = 0; i < batch.OxygenSyncs.Count; i++)
        {
            OutboundOxygenSync oxygen = batch.OxygenSyncs[i];
            PlayerOxygenSnapshot snapshot = oxygen.Oxygen;
            sink.SendPlayerOxygen(oxygen.ConnectionId, in snapshot);
        }

        // After the slot changes, so a window that just took ingots already holds them in the bag (ADR-053).
        for (int i = 0; i < batch.FurnaceStatuses.Count; i++)
        {
            OutboundFurnaceStatus furnace = batch.FurnaceStatuses[i];
            FurnaceStatusSnapshot snapshot = furnace.Status;
            sink.SendFurnaceStatus(furnace.ConnectionId, in snapshot);
        }

        // After the slot changes, so a window that just moved items already shows the updated bag (ADR-072).
        for (int i = 0; i < batch.ChestStatuses.Count; i++)
        {
            OutboundChestStatus chest = batch.ChestStatuses[i];
            ChestStatusSnapshot snapshot = chest.Status;
            sink.SendChestStatus(chest.ConnectionId, in snapshot);
        }

        for (int i = 0; i < batch.QuickStacks.Count; i++)
        {
            sink.SendQuickStack(batch.QuickStacks[i].ConnectionId, batch.QuickStacks[i].Moved);
        }

        for (int i = 0; i < batch.NearbyStorages.Count; i++)
        {
            OutboundNearbyStorage storage = batch.NearbyStorages[i];
            sink.SendNearbyStorage(storage.ConnectionId, storage.ItemIds, storage.Totals);
        }

        // After the slot changes and wallet syncs, so a completed trade window closes over the bag it filled (ADR-059).
        for (int i = 0; i < batch.PetStatuses.Count; i++)
        {
            OutboundPetStatus pet = batch.PetStatuses[i];
            PetStatusSnapshot petStatus = pet.Status;
            sink.SendPetStatus(pet.ConnectionId, in petStatus);
        }

        for (int i = 0; i < batch.DuelStatuses.Count; i++)
        {
            OutboundDuelStatus duel = batch.DuelStatuses[i];
            DuelStatusSnapshot snapshot = duel.Status;
            sink.SendDuelStatus(duel.ConnectionId, in snapshot);
        }

        for (int i = 0; i < batch.GuildWarStatuses.Count; i++)
        {
            OutboundGuildWarStatus war = batch.GuildWarStatuses[i];
            GuildWarStatusSnapshot snapshot = war.Status;
            sink.SendGuildWarStatus(war.ConnectionId, in snapshot);
        }

        for (int i = 0; i < batch.PlayerTradeInvites.Count; i++)
        {
            OutboundPlayerTradeInvite invite = batch.PlayerTradeInvites[i];
            PlayerTradeInviteSnapshot snapshot = invite.Invite;
            sink.SendPlayerTradeInvite(invite.ConnectionId, in snapshot);
        }

        for (int i = 0; i < batch.PlayerTradeStatuses.Count; i++)
        {
            OutboundPlayerTradeStatus trade = batch.PlayerTradeStatuses[i];
            PlayerTradeStatusSnapshot snapshot = trade.Status;
            sink.SendPlayerTradeStatus(trade.ConnectionId, in snapshot);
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
            sink.SendTraderStock(trader.ConnectionId, in snapshot);
        }

        for (int i = 0; i < batch.ActionRefusals.Count; i++)
        {
            OutboundActionRefusal refusal = batch.ActionRefusals[i];
            sink.SendActionRefused(refusal.ConnectionId, refusal.RequestOpCode, refusal.Status);
        }

        for (int i = 0; i < batch.PlayerDeaths.Count; i++)
        {
            OutboundPlayerDeath outbound = batch.PlayerDeaths[i];
            PlayerDeathSnapshot death = outbound.Death;
            sink.SendPlayerDeath(outbound.ConnectionId, in death);
        }

        for (int i = 0; i < batch.EnhancementAnnouncements.Count; i++)
        {
            OutboundEnhancementAnnouncement notice = batch.EnhancementAnnouncements[i];
            sink.SendEnhancementAnnouncement(
                recipientsSpan.Slice(notice.RecipientsOffset, notice.RecipientsCount),
                notice.PlayerName,
                notice.ItemId,
                notice.Outcome,
                notice.Level);
        }

        for (int i = 0; i < batch.SystemNotices.Count; i++)
        {
            OutboundSystemNotice notice = batch.SystemNotices[i];
            sink.SendSystemNotice(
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
            sink.SendEntityAttackPhase(recipientsSpan.Slice(phase.RecipientsOffset, phase.RecipientsCount), in snapshot);
        }

        for (int i = 0; i < batch.ConstructionChanges.Count; i++)
        {
            OutboundConstructionChange cc = batch.ConstructionChanges[i];
            sink.SendConstructionChanged(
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
            sink.SendCodexProgress(
                progress.ConnectionId,
                progress.Kind,
                progress.TargetId,
                progress.NewCount,
                progress.UnlockedDropItemIds);
        }

        for (int i = 0; i < batch.CodexStatuses.Count; i++)
        {
            (ulong connId, Carbon.Abstractions.World.Codex.WorldCodexOutcome codexSnapshot) = batch.CodexStatuses[i];
            sink.SendCodexStatus(connId, in codexSnapshot);
        }

        batch.Clear();
    }
}
