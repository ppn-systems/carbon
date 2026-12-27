// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Contracts.Social.Commands;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Commands.Orders;

/// <summary>Sends the lines of an outcome to a connection in order, and then does what waited for the answer.</summary>
public sealed class CommandAnswerDelivery(ICommandAnswerPort port, Func<ulong> currentTick, ILogger? logger)
{
    /// <summary>Sends <paramref name="outcome"/> to <paramref name="connectionId"/>; a failed send is logged, not thrown.</summary>
    public async Task DeliverAsync(ulong connectionId, ushort sequenceId, CommandOutcome outcome)
    {
        try
        {
            await this.SendAsync(connectionId, sequenceId, outcome).ConfigureAwait(false);
            if (outcome.AdditionalLines is { Count: > 0 } lines)
            {
                for (int i = 0; i < lines.Count; i++)
                {
                    await this.SendAsync(connectionId, sequenceId, lines[i]).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger?.LogWarning(ex, "The answer of a command could not be sent to connection {ConnectionId}.", connectionId);
        }
        finally
        {
            outcome.AfterAnswer?.Invoke();
        }
    }

    private ValueTask SendAsync(ulong connectionId, ushort sequenceId, CommandOutcome line) =>
        line.Code == CommandFeedbackCode.None
            ? ValueTask.CompletedTask
            : port.AnswerAsync(connectionId, sequenceId, line.Code, line.IsError, line.Args, currentTick());
}
