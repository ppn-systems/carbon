// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Contracts.Adventures.Towers.S2C;

namespace Carbon.Handlers.Adventures;

/// <summary>Writes a tower snapshot into its packet, for both the reply and the push.</summary>
public static class TowerStatusPackets
{
    /// <summary>Sets every field of <paramref name="packet"/> (a pooled packet keeps nothing).</summary>
    public static void Populate(TowerChangedEvent packet, in TowerStatusSnapshot status)
    {
        ArgumentNullException.ThrowIfNull(packet);
        packet.Error = status.Error;
        packet.IsReply = status.IsReply;
        packet.Phase = status.Phase;
        packet.EndReason = status.EndReason;
        packet.Floor = status.Floor;
        packet.MonstersLeft = status.MonstersLeft;
        packet.SecondsLeft = status.SecondsLeft;
        packet.LimitSeconds = status.LimitSeconds;
        packet.HighestFloor = status.HighestFloor;
        packet.PaidFloor = status.PaidFloor;
        packet.Gold = status.Gold;
        packet.IsHeld = status.IsHeld;
        packet.Items = status.Items ?? [];
        packet.Heights = status.Heights ?? [];
        packet.ChestItems = status.ChestItems ?? [];
    }
}
