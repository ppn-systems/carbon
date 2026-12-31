// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Attacks.C2S;
using Carbon.Contracts.Entities.Movement.C2S;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.World.Player;

/// <summary>Movement and attack input: the hot path of play.</summary>
[PacketHandler("Carbon.Movement")]
public sealed class MovementHandlers
{
    private readonly IConnectionPort<IWorldInputService> _input;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="MovementHandlers"/> class.</summary>
    public MovementHandlers(IConnectionPort<IWorldInputService> input, ISessionTransportRegistry transports)
    {
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x4000</c>. Enqueues client directional movement onto the next fixed world tick.</summary>
    [PacketOpcode(EntityOpCode.MoveCharacter)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketDelivery(DeliveryMethod.UnreliableSequenced, 1)]
    public ValueTask HandleMoveCharacterAsync(IPacketContext<MoveCharacter> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        MoveCharacter req = context.Packet;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        _input.Resolve(connectionId).EnqueueMoveInput(connectionId,
            req.ClientTick,
            new Vector2(req.DirectionX, req.DirectionY),
            req.Sprint,
            req.Jump);

        return ValueTask.CompletedTask;
    }

    /// <summary>Opcode <c>0x4040</c>. Validates and queues a combat attack input.</summary>
    [PacketOpcode(EntityOpCode.PerformAttack)]
    [PacketPermission(PermissionLevel.USER)]
    public ValueTask HandlePerformAttackAsync(IPacketContext<PerformAttack> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        PerformAttack req = context.Packet;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        OpStatus status = _input.Resolve(connectionId).EnqueueAttackInput(connectionId,
            req.TargetNetworkId,
            new Vector2(req.AimX, req.AimY),
            req.AbilitySlot);

        return req.SequenceId != 0
            ? PacketReplies.SendMutationAsync(context, status, EntityOpCode.PerformAttack)
            : ValueTask.CompletedTask;
    }
}
