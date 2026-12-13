// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Codex;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Objects;
using Carbon.Host.Networking.Columns;

namespace Carbon.Host.Networking;

internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendInventorySlotChanged(ulong connectionId, ushort slotIndex, uint itemId, int quantity, float durability, byte upgradeLevel = 0, float freshnessSeconds = 0f, ulong enchantLines = 0UL, byte enchantCount = 0)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchInventorySlotChangedAsync(conn, slotIndex, itemId, quantity, durability, upgradeLevel, freshnessSeconds, enchantLines, enchantCount, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerStatsSync(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default)
    {
        if (!this.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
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

        _ = DispatchPlayerStatsSyncAsync(conn, snapshot, columns, _cooldownColumns, _logger);
    }

    /// <inheritdoc/>
    public void SendItemDurabilityAlert(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchItemDurabilityAlertAsync(conn, kind, itemId, upgradeLevel, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchStaminaStatusAsync(conn, exhausted, refusalCount, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerDeath(ulong connectionId, in PlayerDeathSnapshot death)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPlayerDeathAsync(conn, death, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPlayerOxygenAsync(conn, oxygen, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendCodexStatus(ulong connectionId, in WorldCodexOutcome snapshot)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchCodexStatusAsync(conn, snapshot, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendCodexProgress(
        ulong connectionId,
        CodexProgressKind kind,
        ushort targetId,
        uint newCount,
        ulong unlockedTitleMask,
        ushort newlyUnlockedTitleId)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchCodexProgressAsync(conn, kind, targetId, newCount, unlockedTitleMask, newlyUnlockedTitleId, _logger);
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
        ILogger logger)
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

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(InventorySlotChanged), ex);
        }
    }

    private static async Task DispatchPlayerStatsSyncAsync(
        IConnection connection,
        PlayerStatsSnapshot snapshot,
        CooldownColumns cooldowns,
        TypedObjectPool<CooldownColumns> pool,
        ILogger logger)
    {
        try
        {
            using PacketScope<PlayerStatsSync> lease = PacketFactory<PlayerStatsSync>.Acquire();
            PlayerStatsSync pkt = lease.Value;
            PopulatePlayerStatsSync(pkt, in snapshot, cooldowns);

            try
            {
                await SendStreamAsync(connection, pkt).ConfigureAwait(false);
            }
            finally
            {
                ClearPlayerStatsColumns(pkt);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(PlayerStatsSync), ex);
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
        pkt.Level = snapshot.Level;
        pkt.Experience = snapshot.Experience;
        pkt.XpToNextLevel = snapshot.XpToNextLevel;
        pkt.CurrentHealth = snapshot.CurrentHealth;
        pkt.MaxHealth = snapshot.MaxHealth;
        pkt.CurrentMana = snapshot.CurrentMana;
        pkt.MaxMana = snapshot.MaxMana;
        pkt.CurrentStamina = snapshot.CurrentStamina;
        pkt.MaxStamina = snapshot.MaxStamina;
        pkt.Defense = snapshot.Defense;
        pkt.LeveledUp = snapshot.LeveledUp;
        pkt.Traits = snapshot.Traits;
        pkt.UnlockedSkillMask = snapshot.UnlockedSkillMask;
        pkt.UnspentStatPoints = snapshot.UnspentStatPoints;
        pkt.UnspentSkillPoints = snapshot.UnspentSkillPoints;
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

    private static async Task DispatchItemDurabilityAlertAsync(IConnection connection, DurabilityAlertKind kind, uint itemId, byte upgradeLevel, ILogger logger)
    {
        try
        {
            using PacketScope<ItemDurabilityAlert> lease = PacketFactory<ItemDurabilityAlert>.Acquire();
            ItemDurabilityAlert pkt = lease.Value;
            pkt.Kind = kind;
            pkt.ItemId = (ushort)itemId;
            pkt.UpgradeLevel = upgradeLevel;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(ItemDurabilityAlert), ex);
        }
    }

    private static async Task DispatchStaminaStatusAsync(IConnection connection, bool exhausted, uint refusalCount, ILogger logger)
    {
        try
        {
            using PacketScope<StaminaStatusSync> lease = PacketFactory<StaminaStatusSync>.Acquire();
            StaminaStatusSync pkt = lease.Value;
            pkt.Exhausted = exhausted;
            pkt.RefusalCount = refusalCount;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(StaminaStatusSync), ex);
        }
    }

    private static async Task DispatchPlayerDeathAsync(IConnection connection, PlayerDeathSnapshot death, ILogger logger)
    {
        try
        {
            using PacketScope<PlayerDeath> lease = PacketFactory<PlayerDeath>.Acquire();
            PlayerDeath pkt = lease.Value;
            pkt.Cause = death.Cause;
            pkt.KillerArchetypeId = death.KillerArchetypeId;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(PlayerDeath), ex);
        }
    }

    private static async Task DispatchPlayerOxygenAsync(IConnection connection, PlayerOxygenSnapshot oxygen, ILogger logger)
    {
        try
        {
            using PacketScope<PlayerOxygenSync> lease = PacketFactory<PlayerOxygenSync>.Acquire();
            PlayerOxygenSync pkt = lease.Value;
            pkt.OxygenMs = oxygen.OxygenMs;
            pkt.MaxOxygenMs = oxygen.MaxOxygenMs;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(PlayerOxygenSync), ex);
        }
    }

    private static async Task DispatchCodexStatusAsync(IConnection connection, WorldCodexOutcome snapshot, ILogger logger)
    {
        try
        {
            using PacketScope<CodexStatusSync> lease = PacketFactory<CodexStatusSync>.Acquire();
            CodexStatusSync pkt = lease.Value;
            pkt.Status = snapshot.Status;
            pkt.DiscoveredBiomeMask = snapshot.DiscoveredBiomeMask;
            pkt.UnlockedTitleMask = snapshot.UnlockedTitleMask;
            pkt.CosmeticHeadId = snapshot.CosmeticHeadId;
            pkt.CosmeticChestId = snapshot.CosmeticChestId;
            pkt.CosmeticLegsId = snapshot.CosmeticLegsId;
            pkt.CosmeticFeetId = snapshot.CosmeticFeetId;
            pkt.EquippedTitleId = snapshot.EquippedTitleId;
            pkt.MonsterArchetypeIds = snapshot.MonsterArchetypeIds;
            pkt.MonsterKillCounts = snapshot.MonsterKillCounts;
            pkt.DiscoveredItemIds = snapshot.DiscoveredItemIds;
            pkt.DropOwnerArchetypeIds = snapshot.DropOwnerArchetypeIds;
            pkt.DropItemIds = snapshot.DropItemIds;

            try
            {
                await SendStreamAsync(connection, pkt).ConfigureAwait(false);
            }
            finally
            {
                pkt.MonsterArchetypeIds = [];
                pkt.MonsterKillCounts = [];
                pkt.DiscoveredItemIds = [];
                pkt.DropOwnerArchetypeIds = [];
                pkt.DropItemIds = [];
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(CodexStatusSync), ex);
        }
    }

    private static async Task DispatchCodexProgressAsync(
        IConnection connection,
        CodexProgressKind kind,
        ushort targetId,
        uint newCount,
        ulong unlockedTitleMask,
        ushort newlyUnlockedTitleId,
        ILogger logger)
    {
        try
        {
            using PacketScope<CodexProgressSync> lease = PacketFactory<CodexProgressSync>.Acquire();
            CodexProgressSync pkt = lease.Value;
            pkt.Kind = kind;
            pkt.TargetId = targetId;
            pkt.NewCount = newCount;
            pkt.UnlockedTitleMask = unlockedTitleMask;
            pkt.NewlyUnlockedTitleId = newlyUnlockedTitleId;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(CodexProgressSync), ex);
        }
    }
}
