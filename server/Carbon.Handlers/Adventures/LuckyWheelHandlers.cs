// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Contracts.Adventures.LuckyWheel.C2S;
using Carbon.Contracts.Adventures.LuckyWheel.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Adventures;

/// <summary>Lucky wheel packets (ADR-082).</summary>
[PacketHandler("Carbon.LuckyWheel")]
public sealed class LuckyWheelHandlers
{
    private readonly IConnectionPort<IWorldLuckyWheelService> _wheel;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="LuckyWheelHandlers"/> class.</summary>
    public LuckyWheelHandlers(IConnectionPort<IWorldLuckyWheelService> wheel, ISessionTransportRegistry transports)
    {
        _wheel = wheel ?? throw new ArgumentNullException(nameof(wheel));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x60E0</c>. Queues a <c>1x</c> or <c>10x</c> Lucky Wheel spin and answers with <see cref="SpinLuckyWheelReply"/> (ADR-082).</summary>
    [PacketOpcode(AdventureOpCode.SpinLuckyWheel)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleSpinLuckyWheelAsync(IPacketContext<SpinLuckyWheel> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        SpinLuckyWheel request = context.Packet;
        ulong npcNetworkId = request.NpcNetworkId;
        byte spinCount = request.SpinCount;
        LuckyWheelSpinReceipt receipt = await _wheel.Resolve(connectionId).SubmitLuckyWheelSpinAsync(
            connectionId,
            npcNetworkId,
            spinCount).ConfigureAwait(false);

        using PacketScope<SpinLuckyWheelReply> lease = PacketFactory<SpinLuckyWheelReply>.Acquire();
        SpinLuckyWheelReply reply = lease.Value;
        reply.Status = receipt.Status;
        reply.Error = receipt.IsOk
            ? LuckyWheelError.None
            : receipt.Error == LuckyWheelError.None
                ? LuckyWheelError.InvalidRequest
                : receipt.Error;
        reply.SpinCount = receipt.IsOk ? receipt.SpinCount : (byte)0;
        reply.WedgeIndices = receipt.IsOk ? receipt.WedgeIndices : ReadOnlyMemory<byte>.Empty;
        await sender.ReplyAsync(reply, ct).ConfigureAwait(false);
    }
}
