// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.S2C;
using Carbon.Economy.Enhancement;
using Carbon.Items.Crafting;

namespace Carbon.Handlers.Items;

/// <summary>Writes what the forge did into its reply. Every field is set: the packet is pooled.</summary>
internal static class ForgeReplies
{
    /// <summary>Fills the reply to a series: what it did when it ran, else the status alone (ADR-197).</summary>
    public static void Fill(UpgradeInventoryItemReply reply, OpStatus status, ForgeSeriesReport report)
    {
        ArgumentNullException.ThrowIfNull(reply);
        ArgumentNullException.ThrowIfNull(report);
        bool ran = status == OpStatus.Ok;
        ReadOnlySpan<RecipeIngredient> materials = ran ? report.Materials : [];
        ushort[] ids = materials.Length == 0 ? [] : new ushort[materials.Length];
        ushort[] counts = materials.Length == 0 ? [] : new ushort[materials.Length];
        for (int i = 0; i < materials.Length; i++)
        {
            ids[i] = (ushort)materials[i].ItemId;
            counts[i] = (ushort)Math.Min(materials[i].Quantity, ushort.MaxValue);
        }

        reply.Status = status;
        reply.ItemId = ran ? (ushort)report.ItemId : (ushort)0;
        reply.Outcome = ran ? report.LastOutcome : EnhancementOutcome.None;
        reply.NewLevel = ran ? report.LevelAfter : (byte)0;
        reply.ProtectionConsumed = ran && report.LastProtectionSpent;
        reply.Attempts = ran ? (byte)report.Attempts : (byte)0;
        reply.PreviousLevel = ran ? report.LevelBefore : (byte)0;
        reply.GoldSpent = ran ? report.GoldSpent : 0L;
        reply.ScrollsSpent = ran ? (byte)report.ScrollsSpent : (byte)0;
        reply.Stop = ran ? report.Stop : SeriesStop.None;
        reply.MaterialIds = ids;
        reply.MaterialCounts = counts;
    }
}
