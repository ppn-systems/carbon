// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.Extensions;
using Nalix.Codec.Pooling;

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

    internal static async ValueTask ExecuteMutationAsync<TReq, TState>(
        IPacketContext<TReq> context,
        ISessionTransportRegistry transports,
        ushort requestOpCode,
        TState state,
        Func<TState, ulong, TReq, ValueTask<WorldMutationOutcome>> executeAsync)
        where TReq : IPacket
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(transports);
        ArgumentNullException.ThrowIfNull(executeAsync);

        TReq req = context.Packet;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = transports.ResolveLogicalConnectionId(context.Connection);
        WorldMutationOutcome outcome = await executeAsync(state, connectionId, req).ConfigureAwait(false);
        await SendMutationAsync(sender, outcome.Status, requestOpCode, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Answers a world command whose rules tell their refusals by their own event: only an outcome other than
    /// <see cref="OpStatus.Ok"/>, a queue failure, would go unanswered. The sender and the opcode are read from the
    /// pooled context before the first await.
    /// </summary>
    internal static async ValueTask AnswerFailureAsync(
        IPacketSender sender, ValueTask<WorldMutationOutcome> submitted, ushort requestOpCode, CancellationToken ct)
    {
        WorldMutationOutcome outcome = await submitted.ConfigureAwait(false);
        if (outcome.Status != OpStatus.Ok)
        {
            await SendMutationAsync(sender, outcome.Status, requestOpCode, ct).ConfigureAwait(false);
        }
    }

    internal static ValueTask SendMutationAsync<TReq>(
        IPacketContext<TReq> context,
        OpStatus status,
        ushort requestOpCode)
        where TReq : IPacket => SendMutationAsync(context.Sender, status, requestOpCode, context.CancellationToken);

    /// <summary>
    /// Sends a <see cref="MutationResult"/> through a sender captured before an <c>await</c>, so the pooled
    /// <see cref="IPacketContext{TPacket}"/> is never read after it may have been recycled.
    /// </summary>
    internal static ValueTask SendMutationAsync(
        IPacketSender sender,
        OpStatus status,
        ushort requestOpCode,
        CancellationToken ct = default)
    {
        PacketScope<MutationResult> lease = PacketFactory<MutationResult>.Acquire();
        try
        {
            MutationResult result = lease.Value;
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
