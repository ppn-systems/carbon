// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Treasure.C2S;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Adventures;

/// <summary>Treasure hunt packets (ADR-088).</summary>
[PacketHandler("Carbon.Treasure")]
public sealed class TreasureHandlers
{
    private const string Budget = "adventures:treasure";

    private readonly IConnectionPort<IWorldTreasureService> _treasure;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="TreasureHandlers"/> class.</summary>
    public TreasureHandlers(IConnectionPort<IWorldTreasureService> treasure, ISessionTransportRegistry transports)
    {
        _treasure = treasure ?? throw new ArgumentNullException(nameof(treasure));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Digs for the treasure (ADR-088).</summary>
    [PacketOpcode(AdventureOpCode.DigTreasure)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleDigTreasureAsync(IPacketContext<DigTreasure> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, AdventureOpCode.DigTreasure, _treasure, static (treasure, connId, _) =>
            treasure.Resolve(connId).SubmitDigAsync(connId));

    /// <summary>Gives the hunt up.</summary>
    [PacketOpcode(AdventureOpCode.AbandonTreasureHunt)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleAbandonTreasureHuntAsync(IPacketContext<AbandonTreasureHunt> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, AdventureOpCode.AbandonTreasureHunt, _treasure, static (treasure, connId, _) =>
            treasure.Resolve(connId).SubmitGiveUpAsync(connId));
}
