// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Contracts.Social.Commands;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Commands.Orders;

/// <summary>
/// Runs the orders given over the network to their end, one per connection at a time. Once begun, an order is ended only
/// by the end of the server, never by the time limit of the request that carried it (ADR-137).
/// </summary>
public sealed class CommandOrders(
    ICommandDispatcher dispatcher,
    CommandAnswerDelivery delivery,
    ILogger? logger,
    CancellationToken serverStopping) : ICommandOrders
{
    private readonly HashSet<ulong> _running = [];
    private readonly Lock _gate = new();

    /// <inheritdoc/>
    public Task RunAsync(CommandCaller caller, ushort sequenceId, string rawCommand)
    {
        ArgumentNullException.ThrowIfNull(caller);
        bool free;
        lock (_gate)
        {
            free = _running.Add(caller.ConnectionId);
        }

        return free
            ? this.RunToEndAsync(caller, sequenceId, rawCommand)
            : delivery.DeliverAsync(caller.ConnectionId, sequenceId, CommandOutcome.Fail(CommandFeedbackCode.RateLimited));
    }

    private async Task RunToEndAsync(CommandCaller caller, ushort sequenceId, string rawCommand)
    {
        CommandOutcome outcome;
        try
        {
            outcome = await dispatcher.ExecuteAsync(caller, rawCommand, serverStopping).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (serverStopping.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger?.LogError(ex, "A command of {Caller} failed outside its own handling.", caller.CharacterName);
            return;
        }
        finally
        {
            // Freed before the answer leaves: the next order may follow as soon as it arrives.
            lock (_gate)
            {
                _ = _running.Remove(caller.ConnectionId);
            }
        }

        await delivery.DeliverAsync(caller.ConnectionId, sequenceId, outcome).ConfigureAwait(false);
    }
}
