// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Objects;
using Carbon.Host.Networking.Columns;
using Carbon.Handlers.Items;
using Carbon.Progression.Quests;

namespace Carbon.Host.Networking;

internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendInventorySlotChanged(ulong connectionId, ushort slotIndex, uint itemId, int quantity, float durability, byte upgradeLevel = 0, float freshnessSeconds = 0f, ulong enchantLines = 0UL, byte enchantCount = 0, ushort sockets = 0)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchInventorySlotChangedAsync(conn, slotIndex, itemId, quantity, durability, upgradeLevel, freshnessSeconds, enchantLines, enchantCount, sockets, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerStatsSync(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default)
    {
        if (!_sender.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        CooldownColumns columns;
        if (cooldowns.IsEmpty)
        {
            columns = CooldownColumns.Empty;
        }
        else
        {
            columns = _cooldownColumns.Get();
            columns.CopyFrom(cooldowns);
        }

        _ = DispatchPlayerStatsSyncAsync(conn, snapshot, columns, _cooldownColumns, _sender);
    }

    /// <inheritdoc/>
    public void SendItemDurabilityAlert(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchItemDurabilityAlertAsync(conn, kind, itemId, upgradeLevel, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendFishingStatus(ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchFishingStatusAsync(conn, phase, tileX, tileY, itemId, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendShrineStatus(ulong connectionId, ShrinePhase phase, ushort blessingId, int[] tileXs, int[] tileYs)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchShrineStatusAsync(conn, phase, blessingId, tileXs, tileYs, _sender);
        }
    }

    private static async Task DispatchShrineStatusAsync(
        IConnection connection, ShrinePhase phase, ushort blessingId, int[] tileXs, int[] tileYs, StreamSender sender)
    {
        try
        {
            using PacketScope<ShrineStatus> lease = PacketFactory<ShrineStatus>.Acquire();
            ShrineStatus packet = lease.Value;
            packet.Phase = phase;
            packet.BlessingId = blessingId;
            packet.TileXs = tileXs;
            packet.TileYs = tileYs;
            await StreamSender.WriteAsync(connection, packet).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(ShrineStatus), ex);
        }
    }

    /// <inheritdoc/>
    public void SendQuestStatus(ulong connectionId, CharacterQuest quest)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchQuestStatusAsync(conn, quest, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendTreasureStatus(ulong connectionId, TreasureEvent treasureEvent, byte tier, int centreX, int centreY, ushort radiusTiles)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchTreasureStatusAsync(conn, treasureEvent, tier, centreX, centreY, radiusTiles, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendDefenceStatus(ulong connectionId, in DefenceSnapshot status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchDefenceStatusAsync(conn, status, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendTowerStatus(ulong connectionId, in TowerStatusSnapshot status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchTowerStatusAsync(conn, status, _sender);
        }
    }

    private static async Task DispatchTowerStatusAsync(IConnection connection, TowerStatusSnapshot status, StreamSender sender)
    {
        try
        {
            using PacketScope<TowerStatus> lease = PacketFactory<TowerStatus>.Acquire();
            TowerStatus packet = lease.Value;
            TowerStatusPackets.Populate(packet, in status);
            await StreamSender.WriteAsync(connection, packet).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(TowerStatus), ex);
        }
    }

    /// <inheritdoc/>
    public void SendRiftStatus(ulong connectionId, in RiftStatusSnapshot status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchRiftStatusAsync(conn, status, _sender);
        }
    }

    private static async Task DispatchRiftStatusAsync(IConnection connection, RiftStatusSnapshot status, StreamSender sender)
    {
        try
        {
            using PacketScope<RiftStatus> lease = PacketFactory<RiftStatus>.Acquire();
            RiftStatus packet = lease.Value;
            RiftStatusPackets.Populate(packet, in status);
            await StreamSender.WriteAsync(connection, packet).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(RiftStatus), ex);
        }
    }

    /// <inheritdoc/>
    public void SendLightningWarning(ulong connectionId, float x, float y, ulong strikeTick)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchLightningWarningAsync(conn, x, y, strikeTick, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendSeasonStatus(ulong connectionId, SeasonKind season, long endsAtUnixSeconds)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchSeasonStatusAsync(conn, season, endsAtUnixSeconds, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchStaminaStatusAsync(conn, exhausted, refusalCount, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendActionRefused(ulong connectionId, ushort requestOpCode, OpStatus status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchActionRefusedAsync(conn, requestOpCode, status, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerDeath(ulong connectionId, in PlayerDeathSnapshot death)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPlayerDeathAsync(conn, death, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPlayerOxygenAsync(conn, oxygen, _sender);
        }
    }

    private static async Task DispatchInventorySlotChangedAsync(
        IConnection connection,
        ushort slotIndex,
        uint itemId,
        int quantity,
        float durability,
        byte upgradeLevel,
        float freshnessSeconds,
        ulong enchantLines,
        byte enchantCount,
        ushort sockets,
        StreamSender sender)
    {
        try
        {
            using PacketScope<InventorySlotChanged> lease = PacketFactory<InventorySlotChanged>.Acquire();
            InventorySlotChanged pkt = lease.Value;
            pkt.SlotIndex = slotIndex;
            pkt.ItemId = (ushort)itemId;
            pkt.Count = quantity;
            pkt.Durability = durability;
            pkt.UpgradeLevel = upgradeLevel;
            pkt.FreshnessSeconds = freshnessSeconds;
            pkt.EnchantLines = enchantLines;
            pkt.EnchantCount = enchantCount;
            pkt.Sockets = sockets;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(InventorySlotChanged), ex);
        }
    }

    private static async Task DispatchPlayerStatsSyncAsync(
        IConnection connection,
        PlayerStatsSnapshot snapshot,
        CooldownColumns cooldowns,
        TypedObjectPool<CooldownColumns> pool,
        StreamSender sender)
    {
        try
        {
            using PacketScope<PlayerStatsSync> lease = PacketFactory<PlayerStatsSync>.Acquire();
            PlayerStatsSync pkt = lease.Value;
            PopulatePlayerStatsSync(pkt, in snapshot, cooldowns);

            try
            {
                await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
            }
            finally
            {
                ClearPlayerStatsColumns(pkt);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PlayerStatsSync), ex);
        }
        finally
        {
            if (!ReferenceEquals(cooldowns, CooldownColumns.Empty))
            {
                pool.Return(cooldowns);
            }
        }
    }

    internal static void PopulatePlayerStatsSync(
        PlayerStatsSync pkt,
        in PlayerStatsSnapshot snapshot,
        CooldownColumns cooldowns)
    {
        pkt.Power = snapshot.Power;
        pkt.Potential = snapshot.Potential;
        pkt.CurrentHealth = snapshot.CurrentHealth;
        pkt.MaxHealth = snapshot.MaxHealth;
        pkt.CurrentMana = snapshot.CurrentMana;
        pkt.MaxMana = snapshot.MaxMana;
        pkt.CurrentStamina = snapshot.CurrentStamina;
        pkt.MaxStamina = snapshot.MaxStamina;
        pkt.Defense = snapshot.Defense;
        pkt.Traits = snapshot.Traits;
        pkt.UnlockedSkillMask = snapshot.UnlockedSkillMask;
        pkt.TrainingSkillId = snapshot.TrainingSkillId;
        pkt.TrainingTargetRank = snapshot.TrainingTargetRank;
        pkt.TrainingFinishUtcMs = snapshot.TrainingFinishUtcMs;
        pkt.ProgressionBlob = snapshot.ProgressionBlob;
        pkt.CooldownSkillIds = cooldowns.SkillIds;
        pkt.CooldownRemainingSeconds = cooldowns.RemainingSeconds;
        pkt.Food = snapshot.Needs.Food;
        pkt.MaxFood = snapshot.Needs.MaxFood;
        pkt.HungerState = snapshot.Needs.HungerState;
        pkt.Malnutrition = snapshot.Needs.Malnutrition;
        pkt.Mood = snapshot.Needs.Mood;
        pkt.FoodPoisoned = snapshot.Needs.FoodPoisoned;
        pkt.EatProgress = snapshot.Needs.EatProgress;
        pkt.Rest = snapshot.Needs.Rest;
        pkt.MaxRest = snapshot.Needs.MaxRest;
        pkt.RestState = snapshot.Needs.RestState;
        pkt.RestMode = snapshot.Needs.RestMode;
        pkt.EquippedSkillIds = snapshot.EquippedSkillIds;
    }

    internal static void ClearPlayerStatsColumns(PlayerStatsSync pkt)
    {
        pkt.ProgressionBlob = ReadOnlyMemory<byte>.Empty;
        pkt.CooldownSkillIds = ReadOnlyMemory<ushort>.Empty;
        pkt.CooldownRemainingSeconds = ReadOnlyMemory<float>.Empty;
        pkt.EquippedSkillIds = ReadOnlyMemory<ushort>.Empty;
    }

    private static async Task DispatchItemDurabilityAlertAsync(IConnection connection, DurabilityAlertKind kind, uint itemId, byte upgradeLevel, StreamSender sender)
    {
        try
        {
            using PacketScope<ItemDurabilityAlert> lease = PacketFactory<ItemDurabilityAlert>.Acquire();
            ItemDurabilityAlert pkt = lease.Value;
            pkt.Kind = kind;
            pkt.ItemId = (ushort)itemId;
            pkt.UpgradeLevel = upgradeLevel;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(ItemDurabilityAlert), ex);
        }
    }

    private static async Task DispatchDefenceStatusAsync(IConnection connection, DefenceSnapshot status, StreamSender sender)
    {
        try
        {
            using PacketScope<DefenceStatus> lease = PacketFactory<DefenceStatus>.Acquire();
            DefenceStatus pkt = lease.Value;
            pkt.Phase = status.Phase;
            pkt.PostTileX = status.PostTileX;
            pkt.PostTileY = status.PostTileY;
            pkt.Wave = status.Wave;
            pkt.WaveCount = status.WaveCount;
            pkt.MonstersLeft = status.MonstersLeft;
            pkt.PostDurability = status.PostDurability;
            pkt.Seconds = status.Seconds;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(DefenceStatus), ex);
        }
    }

    private static async Task DispatchQuestStatusAsync(IConnection connection, CharacterQuest quest, StreamSender sender)
    {
        try
        {
            using PacketScope<QuestStatus> lease = PacketFactory<QuestStatus>.Acquire();
            QuestStatus pkt = lease.Value;
            pkt.Completed = (ushort)Math.Clamp(quest.Completed, 0, ushort.MaxValue);
            pkt.Accepted = quest.Accepted;
            pkt.Progress = (uint)Math.Clamp(quest.Progress, 0L, uint.MaxValue);
            pkt.Tracked = !quest.Hidden;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(QuestStatus), ex);
        }
    }

    private static async Task DispatchFishingStatusAsync(IConnection connection, FishingPhase phase, int tileX, int tileY, uint itemId, StreamSender sender)
    {
        try
        {
            using PacketScope<FishingStatus> lease = PacketFactory<FishingStatus>.Acquire();
            FishingStatus pkt = lease.Value;
            pkt.Phase = phase;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            pkt.ItemId = (ushort)itemId;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(FishingStatus), ex);
        }
    }

    private static async Task DispatchTreasureStatusAsync(
        IConnection connection, TreasureEvent treasureEvent, byte tier, int centreX, int centreY, ushort radiusTiles, StreamSender sender)
    {
        try
        {
            using PacketScope<TreasureStatus> lease = PacketFactory<TreasureStatus>.Acquire();
            TreasureStatus pkt = lease.Value;
            pkt.Event = treasureEvent;
            pkt.Tier = tier;
            pkt.CentreX = centreX;
            pkt.CentreY = centreY;
            pkt.RadiusTiles = radiusTiles;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(TreasureStatus), ex);
        }
    }

    private static async Task DispatchLightningWarningAsync(IConnection connection, float x, float y, ulong strikeTick, StreamSender sender)
    {
        try
        {
            using PacketScope<LightningWarning> lease = PacketFactory<LightningWarning>.Acquire();
            LightningWarning pkt = lease.Value;
            pkt.X = x;
            pkt.Y = y;
            pkt.StrikeTick = strikeTick;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(LightningWarning), ex);
        }
    }

    private static async Task DispatchSeasonStatusAsync(IConnection connection, SeasonKind season, long endsAtUnixSeconds, StreamSender sender)
    {
        try
        {
            using PacketScope<SeasonStatus> lease = PacketFactory<SeasonStatus>.Acquire();
            SeasonStatus pkt = lease.Value;
            pkt.Season = season;
            pkt.EndsAtUnixSeconds = endsAtUnixSeconds;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(SeasonStatus), ex);
        }
    }

    private static async Task DispatchStaminaStatusAsync(IConnection connection, bool exhausted, uint refusalCount, StreamSender sender)
    {
        try
        {
            using PacketScope<StaminaStatusSync> lease = PacketFactory<StaminaStatusSync>.Acquire();
            StaminaStatusSync pkt = lease.Value;
            pkt.Exhausted = exhausted;
            pkt.RefusalCount = refusalCount;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(StaminaStatusSync), ex);
        }
    }

    private static async Task DispatchActionRefusedAsync(IConnection connection, ushort requestOpCode, OpStatus status, StreamSender sender)
    {
        try
        {
            using PacketScope<MutationResult> lease = PacketFactory<MutationResult>.Acquire();
            MutationResult pkt = lease.Value;
            pkt.RequestOpCode = requestOpCode;
            pkt.Status = status;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(MutationResult), ex);
        }
    }

    private static async Task DispatchPlayerDeathAsync(IConnection connection, PlayerDeathSnapshot death, StreamSender sender)
    {
        try
        {
            using PacketScope<PlayerDeath> lease = PacketFactory<PlayerDeath>.Acquire();
            PlayerDeath pkt = lease.Value;
            pkt.Cause = death.Cause;
            pkt.KillerArchetypeId = death.KillerArchetypeId;
            pkt.GoldDropped = death.GoldDropped;
            pkt.LootLifetimeSeconds = death.LootLifetimeSeconds;
            pkt.ReviveDiamonds = death.ReviveDiamonds;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PlayerDeath), ex);
        }
    }

    private static async Task DispatchPlayerOxygenAsync(IConnection connection, PlayerOxygenSnapshot oxygen, StreamSender sender)
    {
        try
        {
            using PacketScope<PlayerOxygenSync> lease = PacketFactory<PlayerOxygenSync>.Acquire();
            PlayerOxygenSync pkt = lease.Value;
            pkt.OxygenMs = oxygen.OxygenMs;
            pkt.MaxOxygenMs = oxygen.MaxOxygenMs;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PlayerOxygenSync), ex);
        }
    }

    /// <inheritdoc/>
    public void SendFarmPlot(ReadOnlySpan<ulong> recipientConnectionIds, FarmPlotSnapshot plot)
    {
        for (int i = 0; i < recipientConnectionIds.Length; i++)
        {
            if (_sender.TryResolveConnection(recipientConnectionIds[i], out IConnection? conn) && conn is not null)
            {
                _ = DispatchFarmPlotAsync(conn, plot, _sender);
            }
        }
    }

    private static async Task DispatchFarmPlotAsync(IConnection connection, FarmPlotSnapshot plot, StreamSender sender)
    {
        try
        {
            using PacketScope<FarmPlotSync> lease = PacketFactory<FarmPlotSync>.Acquire();
            FarmPlotSync pkt = lease.Value;
            pkt.TileXs = [plot.TileX];
            pkt.TileYs = [plot.TileY];
            pkt.Crops = [plot.Crop];
            pkt.PlotFlags = [plot.Flags];
            pkt.GrownSeconds = [plot.GrownSeconds];
            pkt.WateredSeconds = [plot.WateredSeconds];
            await sender.SendAsync(connection, pkt, nameof(FarmPlotSync)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(FarmPlotSync), ex);
        }
    }
}
