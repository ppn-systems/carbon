// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Handlers.Items;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Adventures.Towers.C2S;
using Carbon.Contracts.Adventures.Towers.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Handlers.Tower;

/// <summary>Challenge tower packets (ADR-095).</summary>
[PacketHandler("Carbon.Tower")]
public sealed class TowerHandlers
{
    private readonly IWorldTowerService _tower;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="TowerHandlers"/> class.</summary>
    public TowerHandlers(IWorldTowerService tower, ISessionTransportRegistry transports)
    {
        _tower = tower ?? throw new ArgumentNullException(nameof(tower));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x6120</c>. Queries, enters, leaves or claims from the challenge tower (ADR-095).</summary>
    [PacketOpcode(AdventureOpCode.TowerCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleTowerCommandAsync(IPacketContext<TowerCommand> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        TowerCommand request = context.Packet;
        TowerAction action = request.Action;
        ulong npcNetworkId = request.NpcNetworkId;
        byte floor = request.Floor;
        TowerStatusSnapshot status = await _tower.SubmitTowerCommandAsync(connectionId, action, npcNetworkId, floor).ConfigureAwait(false);

        using PacketScope<TowerChangedEvent> lease = PacketFactory<TowerChangedEvent>.Acquire();
        TowerChangedEvent reply = lease.Value;
        TowerStatusPackets.Populate(reply, in status);
        await sender.ReplyAsync(reply, ct).ConfigureAwait(false);
    }
}
