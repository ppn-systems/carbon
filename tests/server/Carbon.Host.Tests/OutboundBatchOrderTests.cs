// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Reflection;
using Carbon.Application.World.Replication;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Every kind of message a batch holds is sent once, in the one order clients rely on, and is gone afterwards. A kind
/// that is added to the batch and not staged here fails the first test.
/// </summary>
public sealed class OutboundBatchOrderTests
{
    private static readonly string[] s_order =
    [
        "SendEntityEnteredViewEvent", "SendSkillCastEvent", "SendPlayerActedEvent", "SendChargeLitEvent", "SendCombatHitEvent", "SendEntityLeftViewEvent",
        "SendEntityDeltaBatchEvent", "SendInventorySlotChangedEvent", "SendItemBagOpenedEvent", "SendTreasureChangedEvent", "SendDefenceChangedEvent", "SendQuestChangedEvent",
        "SendFishingChangedEvent", "SendFishFightStartedEvent", "SendAnglerSeenEvent", "SendRiftChangedEvent", "SendTowerChangedEvent", "SendWorldBossChangedEvent",
        "SendSeasonChangedEvent", "SendShrineChangedEvent", "SendSoakChangedEvent", "SendLightningWarningEvent", "SendItemDurabilityAlertEvent", "SendPropChanged",
        "SendStructureChanged", "SendBuildRefusal", "SendFarmPlot", "SendEntityEquipmentChangedEvent", "SendPlayerStatsChangedEvent",
        "SendStaminaStatus", "SendWalletChangedEvent", "SendWorldEnvironment", "SendStatusEffects", "SendPlayerOxygen",
        "SendFurnaceChangedEvent", "SendChestChangedEvent", "SendQuickStack", "SendNearbyStorageChangedEvent", "SendPetsChangedEvent", "SendDuelChangedEvent",
        "SendGuildWarChangedEvent", "SendPlayerTradeInvitedEvent", "SendPlayerTradeChangedEvent", "SendOpenTraderReply", "SendActionRefused",
        "SendPlayerDiedEvent", "SendEnhancementAnnouncedEvent", "SendSystemNoticeEvent", "SendEntityAttackPhaseEvent",
        "SendConstructionChanged", "SendCodexProgress", "SendCodexStatus",
    ];

    [Fact]
    public void Every_kind_of_message_is_sent_once_and_in_its_order()
    {
        OutboundTickBuffer buffer = new();
        TranscriptSink sink = new();
        StageOneOfEach(buffer.Pending);

        buffer.Swap();
        buffer.Dispatch(sink);

        Sent(sink).Should().Equal(s_order);
    }

    [Fact]
    public void A_batch_is_empty_after_it_was_sent()
    {
        OutboundTickBuffer buffer = new();
        TranscriptSink sink = new();
        OutboundBatch staged = buffer.Pending;
        StageOneOfEach(staged);

        buffer.Swap();
        buffer.Dispatch(sink);

        Counts(staged).Should().OnlyContain(count => count == 0);
        buffer.Swap();
        buffer.Dispatch(sink);
        Sent(sink).Should().HaveCount(s_order.Length, "nothing is sent a second time, not even two ticks later");
    }

    private static string[] Sent(TranscriptSink sink) =>
        [.. sink.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split(' ', '(', '|')[0])];

    private static System.Collections.Generic.List<int> Counts(OutboundBatch batch) =>
        [.. Columns(batch).Select(column => (int)column.GetType().GetProperty("Count")!.GetValue(column)!)];

    // Every list and column of the batch, whatever it is called.
    private static object[] Columns(OutboundBatch batch) =>
        [.. typeof(OutboundBatch).GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => property.GetIndexParameters().Length == 0)
            .Select(property => property.GetValue(batch)!)
            .Where(value => value.GetType().GetProperty("Count") is not null)];

    // One message of every kind, all of its fields empty: every property of the batch with an Add.
    private static void StageOneOfEach(OutboundBatch batch)
    {
        foreach (object column in Columns(batch))
        {
            MethodInfo add = column.GetType().GetMethod("Add")!;
            Type message = add.GetParameters()[0].ParameterType;
            _ = add.Invoke(column, [message.IsValueType ? Activator.CreateInstance(message) : null]);
        }
    }
}
