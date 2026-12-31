// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.S2C;
using Carbon.Economy.Gems.Drilling;

namespace Carbon.Handlers.Items.Forge;

/// <summary>Writes what the drill did into its reply. Every field is set: the packet is pooled.</summary>
internal static class GemReplies
{
    /// <summary>Fills the reply to a series: what it did when it ran, else the status alone (ADR-197).</summary>
    public static void Fill(DrillSocketReply reply, OpStatus status, DrillSeriesReport report)
    {
        ArgumentNullException.ThrowIfNull(reply);
        ArgumentNullException.ThrowIfNull(report);
        bool ran = status == OpStatus.Ok;
        reply.Status = status;
        reply.ItemId = ran ? (ushort)report.ItemId : (ushort)0;
        reply.Socket = ran ? report.Socket : (byte)0;
        reply.Attempts = ran ? (byte)report.Attempts : (byte)0;
        reply.GoldSpent = ran ? report.GoldSpent : 0L;
        reply.Stop = ran ? report.Stop : SeriesStop.None;
    }
}
