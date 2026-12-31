// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Combat.Duels;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Duels.C2S;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Adventures;

/// <summary>Duels (ADR-084).</summary>
[PacketHandler("Carbon.Duels")]
public sealed class DuelHandlers
{
    /// <summary>The verbs about a duel share one budget (ADR-191 D8).</summary>
    private const string Budget = "entities:duels";

    private readonly IConnectionPort<IWorldDuelService> _duels;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="DuelHandlers"/> class.</summary>
    /// <param name="duels">Duels of the world a player stands in.</param>
    /// <param name="transports">Resolves the logical connection of a packet.</param>
    public DuelHandlers(IConnectionPort<IWorldDuelService> duels, ISessionTransportRegistry transports)
    {
        _duels = duels ?? throw new ArgumentNullException(nameof(duels));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x40E2</c>. Challenges a player.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(EntityOpCode.InviteToDuel)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleInviteToDuelAsync(IPacketContext<InviteToDuel> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return PacketReplies.AnswerFailureAsync(
            context.Sender, _duels.Resolve(connectionId).SubmitDuelCommandAsync(connectionId, DuelAction.Invite, context.Packet.TargetNetworkId), EntityOpCode.InviteToDuel, context.CancellationToken);
    }

    /// <summary>Opcode <c>0x40E4</c>. Accepts an invitation.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(EntityOpCode.AcceptDuel)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleAcceptDuelAsync(IPacketContext<AcceptDuel> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return PacketReplies.AnswerFailureAsync(
            context.Sender, _duels.Resolve(connectionId).SubmitDuelCommandAsync(connectionId, DuelAction.Accept, context.Packet.TargetNetworkId), EntityOpCode.AcceptDuel, context.CancellationToken);
    }

    /// <summary>Opcode <c>0x40E6</c>. Declines an invitation.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(EntityOpCode.DeclineDuel)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleDeclineDuelAsync(IPacketContext<DeclineDuel> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return PacketReplies.AnswerFailureAsync(
            context.Sender, _duels.Resolve(connectionId).SubmitDuelCommandAsync(connectionId, DuelAction.Decline, context.Packet.TargetNetworkId), EntityOpCode.DeclineDuel, context.CancellationToken);
    }

    /// <summary>Opcode <c>0x40E8</c>. Gives up.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(EntityOpCode.ForfeitDuel)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleForfeitDuelAsync(IPacketContext<ForfeitDuel> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return PacketReplies.AnswerFailureAsync(
            context.Sender, _duels.Resolve(connectionId).SubmitDuelCommandAsync(connectionId, DuelAction.Forfeit, 0UL), EntityOpCode.ForfeitDuel, context.CancellationToken);
    }
}
