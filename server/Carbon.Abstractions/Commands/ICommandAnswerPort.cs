// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Sends the answer of an order to the connection that gave it, after the request that carried it is gone, and says when
/// it has left (ADR-137).
/// </summary>
public interface ICommandAnswerPort
{
    /// <summary>
    /// Sends one line of an answer to <paramref name="connectionId"/>, naming the request it answers; a connection that is
    /// gone takes none.
    /// </summary>
    ValueTask AnswerAsync(ulong connectionId, ushort sequenceId, CommandFeedbackCode code, bool isError, string[] args, ulong serverTick);
}
