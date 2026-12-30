// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Application.World.Replication.Messages.Combat;
using Carbon.Application.World.Replication.Messages.Inventory;
using Carbon.Application.World.Replication.Messages.Player;
using Carbon.Application.World.Replication.Messages.Scene;

namespace Carbon.Application.World.Replication.Sending;

/// <summary>How the news of bodies and fights is sent: who is in view, what they do and what hits them.</summary>
internal static class BodySends
{
    public static void Spawn(in OutboundSpawn m, OutboundBatch _, WorldSinks sinks)
    {
        EntitySpawnSnapshot snapshot = m.Snapshot;
        sinks.Entities.SendEntityEnteredViewEvent(m.ConnectionId, in snapshot);
    }

    public static void Rest(in OutboundRest m, OutboundBatch batch, WorldSinks sinks) =>
        sinks.Entities.SendRestChangedEvent(
            batch.RecipientsOf(m.RecipientsOffset, m.RecipientsCount), m.NetworkId, m.Mode, m.BedTileX, m.BedTileY);

    public static void SkillCast(in OutboundSkillCast m, OutboundBatch batch, WorldSinks sinks) =>
        sinks.Combat.SendSkillCastEvent(
            batch.RecipientsOf(m.RecipientsOffset, m.RecipientsCount), m.CasterNetworkId, m.AbilitySlot, m.AimX, m.AimY, m.SkillRank);

    public static void PlayerAct(in OutboundPlayerAct m, OutboundBatch batch, WorldSinks sinks) =>
        sinks.Combat.SendPlayerActedEvent(
            batch.RecipientsOf(m.RecipientsOffset, m.RecipientsCount), m.NetworkId, m.Act, m.ItemId, m.AimX, m.AimY);

    public static void CombatHit(in OutboundCombatHit m, OutboundBatch batch, WorldSinks sinks) =>
        sinks.Combat.SendCombatHitEvent(
            batch.RecipientsOf(m.RecipientsOffset, m.RecipientsCount),
            m.AttackerNetworkId,
            m.DefenderNetworkId,
            m.Damage,
            m.RemainingHealth,
            m.IsCritical,
            m.IsKilled,
            m.StatusEffectId,
            m.StatusEffectLevel);

    public static void Despawn(in OutboundDespawn m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Entities.SendEntityLeftViewEvent(m.ConnectionId, m.NetworkId);

    public static void Delta(in OutboundDelta m, OutboundBatch batch, WorldSinks sinks) =>
        sinks.Entities.SendEntityDeltaBatchEvent(
            m.ConnectionId,
            m.ServerTick,
            m.LastClientTick,
            m.SelfX,
            m.SelfY,
            CollectionsMarshal.AsSpan(batch.DeltaEntries).Slice(m.Offset, m.Count));

    public static void AnglerSeen(in OutboundAnglerSeen m, OutboundBatch batch, WorldSinks sinks) =>
        sinks.Fishing.SendAnglerSeenEvent(
            batch.RecipientsOf(m.RecipientsOffset, m.RecipientsCount), m.NetworkId, m.Cast, m.TileX, m.TileY, m.ItemId, m.Size);

    public static void EquipmentChange(in OutboundEquipmentChange m, OutboundBatch batch, WorldSinks sinks) =>
        sinks.Entities.SendEntityEquipmentChangedEvent(
            batch.RecipientsOf(m.RecipientsOffset, m.RecipientsCount),
            m.NetworkId,
            m.HeadId,
            m.ChestId,
            m.LegsId,
            m.FeetId,
            m.WeaponId,
            m.WeaponUpgrade,
            m.Power,
            m.MaxHealth,
            m.WeaponEnchantLines,
            m.ArmorFx);

    public static void AttackPhase(in OutboundAttackPhase m, OutboundBatch batch, WorldSinks sinks)
    {
        AttackPhaseSnapshot snapshot = m.Snapshot;
        sinks.Combat.SendEntityAttackPhaseEvent(batch.RecipientsOf(m.RecipientsOffset, m.RecipientsCount), in snapshot);
    }
}
