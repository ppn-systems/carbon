// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.Extensions;
using Nalix.Codec.Pooling;
using Carbon.Abstractions.Session;

namespace Carbon.Handlers.Internal;

internal static class PacketReplies
{
    internal static async ValueTask ExecuteMutationAsync<TReq>(
        IPacketContext<TReq> context,
        ISessionTransportRegistry transports,
        ushort requestOpCode,
        Func<ulong, TReq, ValueTask<WorldMutationOutcome>> executeAsync)
        where TReq : IPacket
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(transports);
        ArgumentNullException.ThrowIfNull(executeAsync);

        TReq req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await executeAsync(connectionId, req).ConfigureAwait(false);
        await SendMutationAsync(sender, outcome.Status, requestOpCode, ct).ConfigureAwait(false);
    }

    internal static ValueTask SendMutationAsync<TReq>(
        IPacketContext<TReq> context,
        OpStatus status,
        ushort requestOpCode)
        where TReq : IPacket => SendMutationAsync(context.Sender, status, requestOpCode, context.CancellationToken);

    /// <summary>
    /// Sends a <see cref="MutationResultEvent"/> through a sender captured before an <c>await</c>, so the pooled
    /// <see cref="IPacketContext{TPacket}"/> is never read after it may have been recycled.
    /// </summary>
    internal static ValueTask SendMutationAsync(
        IPacketSender sender,
        OpStatus status,
        ushort requestOpCode,
        CancellationToken ct = default)
    {
        PacketScope<MutationResultEvent> lease = PacketFactory<MutationResultEvent>.Acquire();
        try
        {
            MutationResultEvent result = lease.Value;
            result.Status = status;
            result.RequestOpCode = requestOpCode;
            return sender.ReplyAsync(result, ct).DisposeOnCompletionAsync(lease);
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }
}
