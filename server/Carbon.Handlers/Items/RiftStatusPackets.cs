// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Adventures.Rifts.S2C;

namespace Carbon.Handlers.Items;

/// <summary>Writes a rift snapshot into its packet, for both the reply and the push.</summary>
public static class RiftStatusPackets
{
    /// <summary>Sets every field of <paramref name="packet"/> (a pooled packet keeps nothing).</summary>
    public static void Populate(RiftChangedEvent packet, in RiftStatusSnapshot status)
    {
        ArgumentNullException.ThrowIfNull(packet);
        packet.Status = status.Status;
        packet.Error = status.Error;
        packet.IsReply = status.IsReply;
        packet.Phase = status.Phase;
        packet.EndReason = status.EndReason;
        packet.Tier = status.Tier;
        packet.Level = status.Level;
        packet.FirstModifier = status.FirstModifier;
        packet.SecondModifier = status.SecondModifier;
        packet.Room = status.Room;
        packet.MonstersLeft = status.MonstersLeft;
        packet.SecondsLeft = status.SecondsLeft;
        packet.BestTier = status.BestTier;
        packet.MaxTier = status.MaxTier;
        packet.RewardsToday = status.RewardsToday;
        packet.Gold = status.Gold;
        packet.Shards = status.Shards;
        packet.Scrolls = status.Scrolls;
        packet.ItemsMailed = status.ItemsMailed;
        packet.SelfIndex = status.SelfIndex;
        packet.MemberCount = status.MemberCount;
        packet.AgreedMask = status.AgreedMask;
        packet.DownMask = status.DownMask;
        packet.AwayMask = status.AwayMask;
        packet.RespawnSeconds = status.RespawnSeconds;
        packet.Member0 = status.Member0 ?? string.Empty;
        packet.Member1 = status.Member1 ?? string.Empty;
        packet.Member2 = status.Member2 ?? string.Empty;
        packet.Member3 = status.Member3 ?? string.Empty;
        packet.Member4 = status.Member4 ?? string.Empty;
    }
}
