// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Middleware;
using Nalix.Abstractions.Networking.Packets;

namespace Carbon.Handlers.Gates;

/// <summary>
/// The one place every command of a player is asked whether its sender only looks on (ADR-202 D11), ahead of every
/// handler. A refused command is answered <see cref="OpStatus.Forbidden"/> and goes no further.
/// </summary>
/// <param name="spectators">Who looks on.</param>
/// <param name="transports">Which session a transport belongs to.</param>
[MiddlewareOrder(-10)] // After permissions (-50), before anything that counts or records the packet.
public sealed class SpectatorGate(IWorldSpectators spectators, ISessionTransportRegistry transports) : IPacketMiddleware<IPacket>
{
    /// <inheritdoc/>
    public ValueTask InvokeAsync(IPacketContext<IPacket> context, Func<CancellationToken, ValueTask> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        ushort opCode = context.Packet.Header.OpCode;
        return SpectatorCommands.Refused.Contains(opCode) && spectators.IsSpectator(transports.ResolveLogicalConnectionId(context.Connection))
            ? PacketReplies.SendMutationAsync(context, OpStatus.Forbidden, opCode)
            : next(context.CancellationToken);
    }
}
