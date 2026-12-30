// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Player;
using Carbon.Contracts.Adventures.Treasure;

namespace Carbon.Application.World.Treasure;

/// <summary>Tells a hunter what happened, with the circle of the hunt it happened to. The tile never leaves the server.</summary>
internal sealed class TreasureStatuses(OutboundTickBuffer outbound, WorldTables tables)
{
    public void QueueLocked(ulong connectionId, TreasureEvent treasureEvent, TreasureHunt? hunt = null) =>
        outbound.Pending.TreasureStatuses.Add(new OutboundTreasureStatus(
            connectionId,
            treasureEvent,
            hunt?.Record.Tier ?? 0,
            hunt?.Record.CentreX ?? 0,
            hunt?.Record.CentreY ?? 0,
            hunt is null ? (ushort)0 : (ushort)(tables.Treasure?.Settings.CircleRadiusTiles ?? 0)));
}
