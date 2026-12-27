// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Commands.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>The command tree and the feedback of commands.</summary>
internal sealed class CommandOutboundSink : ICommandOutboundSink
{
    private readonly StreamSender _sender;

    public CommandOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendCommandTree(ulong connectionId, string[] entries)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            StreamSender.Forget(DispatchCommandTreeAsync(conn, entries ?? [], _sender));
        }
    }

    /// <inheritdoc/>
    public void SendCommandFeedbackEvent(ulong connectionId, CommandFeedbackCode code, bool isError, string[] args, ulong serverTick)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            StreamSender.Forget(CommandFeedbackPackets.SendAsync(_sender, conn, code, isError, args ?? [], serverTick));
        }
    }

    private static async ValueTask DispatchCommandTreeAsync(IConnection connection, string[] entries, StreamSender sender)
    {
        using PacketScope<CommandTreeChangedEvent> lease = PacketFactory<CommandTreeChangedEvent>.Acquire();
        CommandTreeChangedEvent pkt = lease.Value;
        pkt.Entries = entries;
        try
        {
            await sender.SendAsync(connection, pkt, nameof(CommandTreeChangedEvent)).ConfigureAwait(false);
        }
        finally
        {
            pkt.Entries = [];
        }
    }
}
