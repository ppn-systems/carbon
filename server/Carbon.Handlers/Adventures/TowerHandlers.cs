// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World.Activities;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Towers.C2S;
using Carbon.Contracts.Adventures.Towers.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Adventures;

/// <summary>Challenge tower packets (ADR-225).</summary>
[PacketHandler("Carbon.Tower")]
public sealed class TowerHandlers
{
    private const string Budget = "adventures:tower";

    private readonly IWorldTowerService _tower;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="TowerHandlers"/> class.</summary>
    public TowerHandlers(IWorldTowerService tower, ISessionTransportRegistry transports)
    {
        _tower = tower ?? throw new ArgumentNullException(nameof(tower));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Answers with progress and rewards (ADR-225).</summary>
    [PacketOpcode(AdventureOpCode.ViewTower)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleViewTowerAsync(IPacketContext<ViewTower> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return ReplyAsync(context.Sender, _tower.ViewTowerAsync(connectionId, context.Packet.NpcNetworkId), context.CancellationToken);
    }

    /// <summary>Starts a run.</summary>
    [PacketOpcode(AdventureOpCode.EnterTower)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleEnterTowerAsync(IPacketContext<EnterTower> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return ReplyAsync(context.Sender, _tower.EnterTowerAsync(connectionId, context.Packet.NpcNetworkId, context.Packet.Floor), context.CancellationToken);
    }

    /// <summary>Leaves the run.</summary>
    [PacketOpcode(AdventureOpCode.LeaveTower)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleLeaveTowerAsync(IPacketContext<LeaveTower> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return ReplyAsync(context.Sender, _tower.LeaveTowerAsync(connectionId), context.CancellationToken);
    }

    /// <summary>Takes what waits at the keeper.</summary>
    [PacketOpcode(AdventureOpCode.ClaimTowerReward)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleClaimTowerRewardAsync(IPacketContext<ClaimTowerReward> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return ReplyAsync(context.Sender, _tower.ClaimTowerRewardAsync(connectionId, context.Packet.NpcNetworkId), context.CancellationToken);
    }

    /// <summary>Ends the rest before the next floor.</summary>
    [PacketOpcode(AdventureOpCode.StartNextTowerFloor)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleStartNextTowerFloorAsync(IPacketContext<StartNextTowerFloor> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return ReplyAsync(context.Sender, _tower.StartNextTowerFloorAsync(connectionId), context.CancellationToken);
    }

    private static async ValueTask ReplyAsync(IPacketSender sender, ValueTask<TowerStatusSnapshot> asked, CancellationToken ct)
    {
        TowerStatusSnapshot status = await asked.ConfigureAwait(false);
        using PacketScope<TowerChangedEvent> lease = PacketFactory<TowerChangedEvent>.Acquire();
        TowerStatusPackets.Populate(lease.Value, in status);
        await sender.ReplyAsync(lease.Value, ct).ConfigureAwait(false);
    }
}
