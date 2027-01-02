// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using Carbon.Contracts.Items.Bags;
using Carbon.Abstractions.World.Commerce.Trading;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Abstractions.World.Travel;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Items.Storage;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Notices;
using Carbon.Progression.Quests;
using Carbon.Simulation.Fishing;
using Carbon.Testing;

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

    public override void SendEntityEnteredViewEvent(ulong connectionId, in EntitySpawnSnapshot spawn) =>
        this.Record(nameof(SendEntityEnteredViewEvent), connectionId, spawn);

    public override void SendGuildWarChangedEvent(ulong connectionId, in GuildWarStatusSnapshot status) =>
        this.Record(nameof(SendGuildWarChangedEvent), connectionId, status);

    public override void SendTreasureChangedEvent(ulong connectionId, TreasureEvent treasureEvent, byte tier, int centreX, int centreY, ushort radiusTiles) =>
        this.Record(nameof(SendTreasureChangedEvent), connectionId, treasureEvent, tier, centreX, centreY, radiusTiles);

    public override void SendCombatHitEvent(ReadOnlySpan<ulong> recipientConnectionIds, in CombatHitSnapshot hit) =>
        this.Record(nameof(SendCombatHitEvent), recipientConnectionIds.ToArray(), hit.AttackerNetworkId, hit.DefenderNetworkId, hit.Damage, hit.RemainingHealth, hit.IsCritical, hit.IsKilled, hit.StatusEffectId, hit.StatusEffectLevel);

    public override void SendSkillCastEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong casterNetworkId, byte abilitySlot, float aimX, float aimY, byte skillRank) =>
        this.Record(nameof(SendSkillCastEvent), recipientConnectionIds.ToArray(), casterNetworkId, abilitySlot, aimX, aimY, skillRank);

    public override void SendPlayerActedEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, PlayerAct act, ushort itemId, float aimX, float aimY) =>
        this.Record(nameof(SendPlayerActedEvent), recipientConnectionIds.ToArray(), networkId, act, itemId, aimX, aimY);

    public override void SendEntityLeftViewEvent(ulong connectionId, ulong networkId) =>
        this.Record(nameof(SendEntityLeftViewEvent), connectionId, networkId);

    public override void SendEntityDeltaBatchEvent(ulong connectionId, ulong serverTick, uint lastProcessedClientTick, float selfX, float selfY, ReadOnlySpan<EntityDeltaEntry> entries) =>
        this.Record(nameof(SendEntityDeltaBatchEvent), connectionId, serverTick, lastProcessedClientTick, selfX, selfY, entries.ToArray());

    public override void SendPropChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, float durability, bool isDestroyed, byte growthStage) =>
        this.Record(nameof(SendPropChanged), recipientConnectionIds.ToArray(), tileX, tileY, durability, isDestroyed, growthStage);

    public override void SendBuildRefusal(ulong connectionId, OpStatus status) =>
        this.Record(nameof(SendBuildRefusal), connectionId, status);

    public override void SendStructureChanged(ReadOnlySpan<ulong> recipientConnectionIds, int tileX, int tileY, byte structureType, byte doorState, bool isDamaged, bool noRoof) =>
        this.Record(nameof(SendStructureChanged), recipientConnectionIds.ToArray(), tileX, tileY, structureType, doorState, isDamaged, noRoof);

    public override void SendConstructionChanged(ReadOnlySpan<ulong> recipientConnectionIds, in ConstructionSnapshot construction) =>
        this.Record(nameof(SendConstructionChanged), recipientConnectionIds.ToArray(), construction.TileX, construction.TileY, construction.StructureType, construction.Rotation, construction.Stage, construction.Size, construction.Progress, construction.IsDeconstruction);

    public override void SendInventorySlotChangedEvent(ulong connectionId, in ItemSlotWire slot) =>
        this.Record(nameof(SendInventorySlotChangedEvent), connectionId, slot.SlotIndex, slot.Stack.ItemId, slot.Stack.Quantity, slot.Stack.Durability, slot.Stack.UpgradeLevel, slot.FreshnessSeconds, slot.Stack.EnchantLines, slot.Stack.EnchantCount, slot.Stack.Sockets);

    public override void SendEntityEquipmentChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, in EquipmentLook look) =>
        this.Record(nameof(SendEntityEquipmentChangedEvent), recipientConnectionIds.ToArray(), look.NetworkId, look.HeadId, look.ChestId, look.LegsId, look.FeetId, look.WeaponId, look.WeaponUpgrade, look.Power, look.MaxHealth, look.WeaponEnchantLines, look.ArmorFx);

    public override void SendPlayerStatsChangedEvent(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default) =>
        this.Record(nameof(SendPlayerStatsChangedEvent), connectionId, snapshot, cooldowns.ToArray());

    public override void SendWalletChangedEvent(ulong connectionId, long gold, long diamonds, ulong sequence) =>
        this.Record(nameof(SendWalletChangedEvent), connectionId, gold, diamonds, sequence);

    public override void SendChargeLitEvent(ReadOnlySpan<ulong> recipientConnectionIds, in ChargeLitSnapshot charge) =>
        this.Record(nameof(SendChargeLitEvent), recipientConnectionIds.ToArray(), charge);

    public override void SendEntityAttackPhaseEvent(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot) =>
        this.Record(nameof(SendEntityAttackPhaseEvent), recipientConnectionIds.ToArray(), snapshot);

    public override void SendStatusEffects(ulong connectionId, ReadOnlySpan<StatusEffectEntry> entries) =>
        this.Record(nameof(SendStatusEffects), connectionId, entries.ToArray());

    public override void SendItemDurabilityAlertEvent(ulong connectionId, DurabilityAlertKind kind, uint itemId, byte upgradeLevel) =>
        this.Record(nameof(SendItemDurabilityAlertEvent), connectionId, kind, itemId, upgradeLevel);

    public override void SendItemBagOpenedEvent(ulong connectionId, ushort bagItemId, ItemBagDropWire[] drops, ushort[] passing) =>
        this.Record(nameof(SendItemBagOpenedEvent), connectionId, bagItemId, drops, passing);

    public override void SendDefenceChangedEvent(ulong connectionId, in DefenceSnapshot status) =>
        this.Record(nameof(SendDefenceChangedEvent), connectionId, status);

    public override void SendFarmPlot(ReadOnlySpan<ulong> recipientConnectionIds, FarmPlotWire plot) =>
        this.Record(nameof(SendFarmPlot), recipientConnectionIds.ToArray(), plot);

    public override void SendShrineChangedEvent(ulong connectionId, ShrinePhase phase, ShrineTileWire[] used) =>
        this.Record(nameof(SendShrineChangedEvent), connectionId, phase, used);

    public override void SendSoakChangedEvent(ulong connectionId, uint milliseconds) =>
        this.Record(nameof(SendSoakChangedEvent), connectionId, milliseconds);

    public override void SendQuestChangedEvent(ulong connectionId, CharacterQuest quest) =>
        this.Record(nameof(SendQuestChangedEvent), connectionId, quest);

    public override void SendFishingChangedEvent(ulong connectionId, in FishingStatusSnapshot status) =>
        this.Record(nameof(SendFishingChangedEvent), connectionId, status.Phase, status.TileX, status.TileY, status.ItemId, status.IsPerfect, status.Grams, status.Size, status.IsRecord, status.BaitId);

    public override void SendFishFightStartedEvent(ulong connectionId, FishFightSetup setup) =>
        this.Record(nameof(SendFishFightStartedEvent), connectionId, setup?.ZoneSize, setup?.MarkStart, setup?.GaugeStart, setup?.Moves.Length);

    public override void SendAnglerSeenEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, SeenCast cast, int tileX, int tileY, ushort itemId, FishSize size) =>
        this.Record(nameof(SendAnglerSeenEvent), recipientConnectionIds.ToArray(), networkId, cast, tileX, tileY, itemId, size);

    public override void SendRiftChangedEvent(ulong connectionId, in RiftStatusSnapshot status) =>
        this.Record(nameof(SendRiftChangedEvent), connectionId, status);

    public override void SendTowerChangedEvent(ulong connectionId, in TowerStatusSnapshot status) =>
        this.Record(nameof(SendTowerChangedEvent), connectionId, status);

    public override void SendWorldBossChangedEvent(ulong connectionId, in Carbon.Abstractions.World.Snapshots.Combat.WorldBossStatusSnapshot status) =>
        this.Record(nameof(SendWorldBossChangedEvent), connectionId, status);

    public override void SendLightningWarningEvent(ulong connectionId, float x, float y, ulong strikeTick) =>
        this.Record(nameof(SendLightningWarningEvent), connectionId, x, y, strikeTick);

    public override void SendStaminaStatus(ulong connectionId, bool exhausted, uint refusalCount) =>
        this.Record(nameof(SendStaminaStatus), connectionId, exhausted, refusalCount);

    public override void SendOpenTraderReply(ulong connectionId, in TraderStockSnapshot stock) =>
        this.Record(nameof(SendOpenTraderReply), connectionId, stock);

    public override void SendFurnaceChangedEvent(ulong connectionId, in FurnaceStatusSnapshot status) =>
        this.Record(nameof(SendFurnaceChangedEvent), connectionId, status);

    public override void SendQuickStack(ulong connectionId, int moved) =>
        this.Record(nameof(SendQuickStack), connectionId, moved);

    public override void SendNearbyStorageChangedEvent(ulong connectionId, NearbyItemWire[] items) =>
        this.Record(nameof(SendNearbyStorageChangedEvent), connectionId, items);

    public override void SendChestChangedEvent(ulong connectionId, in ChestStatusSnapshot status) =>
        this.Record(nameof(SendChestChangedEvent), connectionId, status);

    public override void SendPlayerTradeInvitedEvent(ulong connectionId, in PlayerTradeInviteSnapshot invite) =>
        this.Record(nameof(SendPlayerTradeInvitedEvent), connectionId, invite);

    public override void SendPetsChangedEvent(ulong connectionId, in Carbon.Abstractions.World.Snapshots.Entities.PetStatusSnapshot status)
    {
        this.Record(nameof(SendPetsChangedEvent), connectionId, status);

        // An inline array has no fields to walk.
        for (int i = 0; i < status.Count; i++)
        {
            this.Record("pet slot", i, status.Slots[i]);
        }
    }

    public override void SendDuelChangedEvent(ulong connectionId, in DuelStatusSnapshot status) =>
        this.Record(nameof(SendDuelChangedEvent), connectionId, status);

    public override void SendPlayerTradeChangedEvent(ulong connectionId, in PlayerTradeStatusSnapshot status) =>
        this.Record(nameof(SendPlayerTradeChangedEvent), connectionId, status);

    public override void SendChatMessageEvent(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, bool isOutgoing) =>
        this.Record(nameof(SendChatMessageEvent), recipientConnectionIds.ToArray(), channel, senderId, senderName, text, isOutgoing);

    public override void SendSystemNoticeEvent(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId) =>
        this.Record(nameof(SendSystemNoticeEvent), recipientConnectionIds.ToArray(), kind, args, noticeId);

    public override void SendSeasonChangedEvent(ulong connectionId, SeasonKind season, long endsAtUnixSeconds) =>
        this.Record(nameof(SendSeasonChangedEvent), connectionId, season, endsAtUnixSeconds);

    public override void SendChatSettingsChangedEvent(ulong connectionId, ushort worldFeeDiamonds) =>
        this.Record(nameof(SendChatSettingsChangedEvent), connectionId, worldFeeDiamonds);

    public override void SendBlockedListChangedEvent(ulong connectionId, string[] names) =>
        this.Record(nameof(SendBlockedListChangedEvent), connectionId, names);

    public override void SendActionRefused(ulong connectionId, ushort requestOpCode, OpStatus status) =>
        this.Record(nameof(SendActionRefused), connectionId, requestOpCode, status);

    public override void SendPlayerDiedEvent(ulong connectionId, in PlayerDeathSnapshot death) =>
        this.Record(nameof(SendPlayerDiedEvent), connectionId, death);

    public override void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen) =>
        this.Record(nameof(SendPlayerOxygen), connectionId, oxygen);

    public override void SendCodexStatus(ulong connectionId, in Carbon.Abstractions.World.Codex.WorldCodexOutcome snapshot) =>
        this.Record(nameof(SendCodexStatus), connectionId, snapshot);

    public override void SendCodexProgress(ulong connectionId, Carbon.Contracts.Adventures.Codex.CodexProgressKind kind, ushort targetId, uint newCount, ushort[] unlockedDropItemIds) =>
        this.Record(nameof(SendCodexProgress), connectionId, kind, targetId, newCount, unlockedDropItemIds);

    public override void SendEnhancementAnnouncedEvent(ReadOnlySpan<ulong> recipientConnectionIds, string playerName, ushort itemId, EnhancementOutcome outcome, byte level) =>
        this.Record(nameof(SendEnhancementAnnouncedEvent), recipientConnectionIds.ToArray(), playerName, itemId, outcome, level);

    public override void SendCommandTree(ulong connectionId, string[] entries) =>
        this.Record(nameof(SendCommandTree), connectionId, entries);

    public override void SendCommandFeedbackEvent(ulong connectionId, CommandFeedbackCode code, bool isError, string[] args) =>
        this.Record(nameof(SendCommandFeedbackEvent), connectionId, code, isError, args);

    public override void SendWorldEnvironment(ulong connectionId, in WorldEnvironmentSnapshot environment) =>
        this.Record(nameof(SendWorldEnvironment), connectionId, environment);

    public override void SendWorldZoneTransferredEvent(ulong connectionId, in WorldTransferOutcome transfer) =>
        this.Record(nameof(SendWorldZoneTransferredEvent), connectionId, transfer);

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
