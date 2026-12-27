// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Notices;
using System;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Testing;
using Carbon.Abstractions.World.Commerce;
using Carbon.Progression.Quests;

namespace Carbon.Host.Tests;

/// <summary>An outbound sink that writes every message, with all of its values, to one ordered transcript.</summary>
internal sealed class TranscriptSink : TestSinks
{
    private readonly StringBuilder _text = new();

    public string Text => _text.ToString();

    public int Length => _text.Length;

    /// <summary>Gets what was written since the transcript was <paramref name="from"/> characters long.</summary>
    public string TextFrom(int from) => _text.ToString(from, _text.Length - from);

    /// <summary>Adds a line that is not a message: a reply, a store write or a step of the script.</summary>
    public void Note(string label, params object?[] values) => this.Record(label, values);

    public override void SendEntitySpawn(ulong connectionId, in EntitySpawnSnapshot spawn) =>
        this.Record(nameof(SendEntitySpawn), connectionId, spawn);

    public override void SendGuildWarStatus(ulong connectionId, in GuildWarStatusSnapshot status) =>
        this.Record(nameof(SendGuildWarStatus), connectionId, status);

    public override void SendTreasureStatus(ulong connectionId, TreasureEvent treasureEvent, byte tier, int centreX, int centreY, ushort radiusTiles) =>
        this.Record(nameof(SendTreasureStatus), connectionId, treasureEvent, tier, centreX, centreY, radiusTiles);

    public override void SendCombatHit(ReadOnlySpan<ulong> recipientConnectionIds, ulong attackerNetworkId, ulong defenderNetworkId, float damage, float remainingHealth, bool isCritical, bool isKilled, ushort statusEffectId, byte statusEffectLevel) =>
        this.Record(nameof(SendCombatHit), recipientConnectionIds.ToArray(), attackerNetworkId, defenderNetworkId, damage, remainingHealth, isCritical, isKilled, statusEffectId, statusEffectLevel);

    public override void SendSkillCastBroadcast(ReadOnlySpan<ulong> recipientConnectionIds, ulong casterNetworkId, byte abilitySlot, float aimX, float aimY, byte skillRank) =>
        this.Record(nameof(SendSkillCastBroadcast), recipientConnectionIds.ToArray(), casterNetworkId, abilitySlot, aimX, aimY, skillRank);

    public override void SendPlayerActed(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, PlayerAct act, ushort itemId, float aimX, float aimY) =>
        this.Record(nameof(SendPlayerActed), recipientConnectionIds.ToArray(), networkId, act, itemId, aimX, aimY);

    public override void SendEntityDespawn(ulong connectionId, ulong networkId) =>
        this.Record(nameof(SendEntityDespawn), connectionId, networkId);

    public override void SendEntityDeltaBatch(ulong connectionId, ulong serverTick, uint lastProcessedClientTick, float selfX, float selfY, ReadOnlySpan<EntityDeltaEntry> entries) =>
        this.Record(nameof(SendEntityDeltaBatch), connectionId, serverTick, lastProcessedClientTick, selfX, selfY, entries.ToArray());

    public override void SendPropChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, float durability, bool isDestroyed, byte growthStage) =>
        this.Record(nameof(SendPropChanged), recipientConnectionIds.ToArray(), tileX, tileY, durability, isDestroyed, growthStage);

    public override void SendBuildRefusal(ulong connectionId, OpStatus status) =>
        this.Record(nameof(SendBuildRefusal), connectionId, status);

    public override void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState, bool isDamaged, bool noRoof) =>
        this.Record(nameof(SendStructureChanged), recipientConnectionIds.ToArray(), tileX, tileY, structureType, doorState, isDamaged, noRoof);

    public override void SendConstructionChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte rotation, byte stage, byte size, float progress, bool isDeconstruction) =>
        this.Record(nameof(SendConstructionChanged), recipientConnectionIds.ToArray(), tileX, tileY, structureType, rotation, stage, size, progress, isDeconstruction);

    public override void SendInventorySlotChanged(ulong connectionId, ushort slotIndex, uint itemId, int quantity, float durability, byte upgradeLevel = 0, float freshnessSeconds = 0f, ulong enchantLines = 0UL, byte enchantCount = 0, ushort sockets = 0) =>
        this.Record(nameof(SendInventorySlotChanged), connectionId, slotIndex, itemId, quantity, durability, upgradeLevel, freshnessSeconds, enchantLines, enchantCount, sockets);

    public override void SendEntityEquipmentChanged(ReadOnlySpan<ulong> recipientConnectionIds, ulong entityNetworkId, ushort headId, ushort chestId, ushort legsId, ushort feetId, ushort weaponId, byte weaponUpgrade, ulong power, float maxHealth = 0f, byte weaponEnchantLines = 0, ArmorVfxSnapshot armorFx = default) =>
        this.Record(nameof(SendEntityEquipmentChanged), recipientConnectionIds.ToArray(), entityNetworkId, headId, chestId, legsId, feetId, weaponId, weaponUpgrade, power, maxHealth, weaponEnchantLines, armorFx);

    public override void SendPlayerStatsSync(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default) =>
        this.Record(nameof(SendPlayerStatsSync), connectionId, snapshot, cooldowns.ToArray());

    public override void SendWalletSync(ulong connectionId, long gold, long diamonds, ulong sequence) =>
        this.Record(nameof(SendWalletSync), connectionId, gold, diamonds, sequence);

    public override void SendEntityAttackPhase(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot) =>
        this.Record(nameof(SendEntityAttackPhase), recipientConnectionIds.ToArray(), snapshot);

    public override void SendStatusEffects(ulong connectionId, ReadOnlySpan<StatusEffectEntry> entries) =>
        this.Record(nameof(SendStatusEffects), connectionId, entries.ToArray());

    public override void SendItemDurabilityAlert(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel) =>
        this.Record(nameof(SendItemDurabilityAlert), connectionId, kind, itemId, upgradeLevel);

    public override void SendDefenceStatus(ulong connectionId, in DefenceSnapshot status) =>
        this.Record(nameof(SendDefenceStatus), connectionId, status);

    public override void SendFarmPlot(ReadOnlySpan<ulong> recipientConnectionIds, Carbon.Abstractions.World.Snapshots.FarmPlotSnapshot plot) =>
        this.Record(nameof(SendFarmPlot), recipientConnectionIds.ToArray(), plot);

    public override void SendShrineStatus(ulong connectionId, ShrinePhase phase, ushort blessingId, int[] tileXs, int[] tileYs) =>
        this.Record(nameof(SendShrineStatus), connectionId, phase, blessingId, tileXs, tileYs);

    public override void SendQuestStatus(ulong connectionId, CharacterQuest quest) =>
        this.Record(nameof(SendQuestStatus), connectionId, quest);

    public override void SendFishingStatus(ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId) =>
        this.Record(nameof(SendFishingStatus), connectionId, phase, tileX, tileY, itemId);

    public override void SendAnglerSeen(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, SeenCast cast, int tileX, int tileY, ushort itemId) =>
        this.Record(nameof(SendAnglerSeen), recipientConnectionIds.ToArray(), networkId, cast, tileX, tileY, itemId);

    public override void SendRiftStatus(ulong connectionId, in RiftStatusSnapshot status) =>
        this.Record(nameof(SendRiftStatus), connectionId, status);

    public override void SendTowerStatus(ulong connectionId, in TowerStatusSnapshot status) =>
        this.Record(nameof(SendTowerStatus), connectionId, status);

    public override void SendWorldBossStatus(ulong connectionId, in Carbon.Abstractions.World.Snapshots.WorldBossStatusSnapshot status) =>
        this.Record(nameof(SendWorldBossStatus), connectionId, status);

    public override void SendLightningWarning(ulong connectionId, float x, float y, ulong strikeTick) =>
        this.Record(nameof(SendLightningWarning), connectionId, x, y, strikeTick);

    public override void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount) =>
        this.Record(nameof(SendStaminaStatus), connectionId, exhausted, refusalCount);

    public override void SendTraderStock(ulong connectionId, in TraderStockSnapshot stock) =>
        this.Record(nameof(SendTraderStock), connectionId, stock);

    public override void SendFurnaceStatus(ulong connectionId, in FurnaceStatusSnapshot status) =>
        this.Record(nameof(SendFurnaceStatus), connectionId, status);

    public override void SendQuickStack(ulong connectionId, int moved) =>
        this.Record(nameof(SendQuickStack), connectionId, moved);

    public override void SendNearbyStorage(ulong connectionId, ushort[] itemIds, int[] totals) =>
        this.Record(nameof(SendNearbyStorage), connectionId, itemIds, totals);

    public override void SendChestStatus(ulong connectionId, in ChestStatusSnapshot status) =>
        this.Record(nameof(SendChestStatus), connectionId, status);

    public override void SendPlayerTradeInvite(ulong connectionId, in PlayerTradeInviteSnapshot invite) =>
        this.Record(nameof(SendPlayerTradeInvite), connectionId, invite);

    public override void SendPetStatus(ulong connectionId, in Carbon.Abstractions.World.Snapshots.PetStatusSnapshot status)
    {
        this.Record(nameof(SendPetStatus), connectionId, status);

        // An inline array has no fields to walk.
        for (int i = 0; i < status.Count; i++)
        {
            this.Record("pet slot", i, status.Slots[i]);
        }
    }

    public override void SendDuelStatus(ulong connectionId, in DuelStatusSnapshot status) =>
        this.Record(nameof(SendDuelStatus), connectionId, status);

    public override void SendPlayerTradeStatus(ulong connectionId, in PlayerTradeStatusSnapshot status) =>
        this.Record(nameof(SendPlayerTradeStatus), connectionId, status);

    public override void SendChatMessage(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, ulong serverTick, bool isOutgoing) =>
        this.Record(nameof(SendChatMessage), recipientConnectionIds.ToArray(), channel, senderId, senderName, text, serverTick, isOutgoing);

    public override void SendSystemNotice(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick) =>
        this.Record(nameof(SendSystemNotice), recipientConnectionIds.ToArray(), kind, args, noticeId, serverTick);

    public override void SendSeasonStatus(ulong connectionId, SeasonKind season, long endsAtUnixSeconds) =>
        this.Record(nameof(SendSeasonStatus), connectionId, season, endsAtUnixSeconds);

    public override void SendChatSettings(ulong connectionId, ushort worldFeeDiamonds) =>
        this.Record(nameof(SendChatSettings), connectionId, worldFeeDiamonds);

    public override void SendBlockedList(ulong connectionId, string[] names) =>
        this.Record(nameof(SendBlockedList), connectionId, names);

    public override void SendActionRefused(ulong connectionId, ushort requestOpCode, OpStatus status) =>
        this.Record(nameof(SendActionRefused), connectionId, requestOpCode, status);

    public override void SendPlayerDeath(ulong connectionId, in PlayerDeathSnapshot death) =>
        this.Record(nameof(SendPlayerDeath), connectionId, death);

    public override void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen) =>
        this.Record(nameof(SendPlayerOxygen), connectionId, oxygen);

    public override void SendCodexStatus(ulong connectionId, in Carbon.Abstractions.World.Codex.WorldCodexOutcome snapshot) =>
        this.Record(nameof(SendCodexStatus), connectionId, snapshot);

    public override void SendCodexProgress(ulong connectionId, Carbon.Contracts.Adventures.Codex.CodexProgressKind kind, ushort targetId, uint newCount, ushort[] unlockedDropItemIds) =>
        this.Record(nameof(SendCodexProgress), connectionId, kind, targetId, newCount, unlockedDropItemIds);

    public override void SendEnhancementAnnouncement(ReadOnlySpan<ulong> recipientConnectionIds, string playerName, ushort itemId, EnhancementOutcome outcome, byte level) =>
        this.Record(nameof(SendEnhancementAnnouncement), recipientConnectionIds.ToArray(), playerName, itemId, outcome, level);

    public override void SendCommandTree(ulong connectionId, string[] entries) =>
        this.Record(nameof(SendCommandTree), connectionId, entries);

    public override void SendCommandFeedback(ulong connectionId, CommandFeedbackCode code, bool isError, string[] args, ulong serverTick) =>
        this.Record(nameof(SendCommandFeedback), connectionId, code, isError, args, serverTick);

    public override void SendWorldEnvironment(ulong connectionId, in WorldEnvironmentSnapshot environment) =>
        this.Record(nameof(SendWorldEnvironment), connectionId, environment);

    public override void SendWorldZoneTransfer(ulong connectionId, in WorldTransferOutcome transfer) =>
        this.Record(nameof(SendWorldZoneTransfer), connectionId, transfer);

    private void Record(string name, params object?[] values)
    {
        _ = _text.Append(name);
        foreach (object? value in values)
        {
            _ = _text.Append(' ');
            Write(_text, value, depth: 0);
        }

        _ = _text.Append('\n');
    }

    // Records and snapshot structs print no array contents on their own, so every property and field is walked.
    private static void Write(StringBuilder text, object? value, int depth)
    {
        switch (value)
        {
            case null:
                _ = text.Append("null");
                return;
            case string s:
                _ = text.Append('"').Append(s).Append('"');
                return;
            case float f:
                _ = text.Append(f.ToString("R", CultureInfo.InvariantCulture));
                return;
            case IFormattable formattable:
                _ = text.Append(formattable.ToString(null, CultureInfo.InvariantCulture));
                return;
            case bool b:
                _ = text.Append(b);
                return;
            case IEnumerable items:
                _ = text.Append('[');
                foreach (object? item in items)
                {
                    Write(text, item, depth + 1);
                    _ = text.Append(',');
                }

                _ = text.Append(']');
                return;
            default:
                break;
        }

        Type type = value.GetType();
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ReadOnlyMemory<>))
        {
            Write(text, type.GetMethod("ToArray")!.Invoke(value, null), depth);
            return;
        }

        if (depth > 6)
        {
            _ = text.Append("...");
            return;
        }

        _ = text.Append(type.Name).Append('{');
        foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
        {
            _ = text.Append(field.Name).Append('=');
            Write(text, field.GetValue(value), depth + 1);
            _ = text.Append(';');
        }

        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.GetIndexParameters().Length == 0 && !property.PropertyType.IsByRefLike)
            {
                _ = text.Append(property.Name).Append('=');
                Write(text, property.GetValue(value), depth + 1);
                _ = text.Append(';');
            }
        }

        _ = text.Append('}');
    }
}
