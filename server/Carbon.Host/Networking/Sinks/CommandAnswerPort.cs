// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Contracts.Social.Commands;
using Nalix.Abstractions.Networking;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Answers the request a command came in, so the client matches the answer to it.</summary>
internal sealed class CommandAnswerPort : ICommandAnswerPort
{
    private readonly StreamSender _sender;

    public CommandAnswerPort(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public ValueTask AnswerAsync(ulong connectionId, ushort sequenceId, CommandFeedbackCode code, bool isError, string[] args, ulong serverTick) =>
        _sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null
            ? CommandFeedbackPackets.SendAsync(_sender, conn, code, isError, args ?? [], serverTick, sequenceId)
            : ValueTask.CompletedTask;
}
