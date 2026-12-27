// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Commands.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>The one writer of <see cref="CommandFeedbackEvent"/>: pushed feedback and the answer to a request.</summary>
internal static class CommandFeedbackPackets
{
    public static async ValueTask SendAsync(
        StreamSender sender,
        IConnection connection,
        CommandFeedbackCode code,
        bool isError,
        string[] args,
        ulong serverTick,
        ushort sequenceId = 0)
    {
        using PacketScope<CommandFeedbackEvent> lease = PacketFactory<CommandFeedbackEvent>.Acquire();
        CommandFeedbackEvent pkt = lease.Value;
        pkt.Code = code;
        pkt.IsError = isError;
        pkt.Args = args;
        pkt.ServerTick = serverTick;
        pkt.SequenceId = sequenceId;
        try
        {
            await sender.SendAsync(connection, pkt, nameof(CommandFeedbackEvent)).ConfigureAwait(false);
        }
        finally
        {
            pkt.Args = [];
        }
    }
}
