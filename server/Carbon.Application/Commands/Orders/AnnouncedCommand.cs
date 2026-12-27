// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.Orders;

/// <summary>A command that can take long: when it does, the player who gave it hears that it has begun (ADR-137).</summary>
internal sealed class AnnouncedCommand(
    ISlashCommand command,
    ICommandOutboundSink sink,
    TimeProvider time,
    Func<ulong> currentTick) : ISlashCommand
{
    /// <summary>How long the answer is waited for before the command says it has begun.</summary>
    internal static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    public CommandDescriptor Descriptor => command.Descriptor;

    public async Task<CommandOutcome> ExecuteAsync(CommandInvocation invocation, CancellationToken ct)
    {
        // Started on the pool: a store that works synchronously would otherwise be done before anybody waits for it.
        Task<CommandOutcome> running = Task.Run(() => command.ExecuteAsync(invocation, ct), CancellationToken.None);
        if (!running.IsCompleted && !invocation.Caller.IsConsole)
        {
            using CancellationTokenSource answered = CancellationTokenSource.CreateLinkedTokenSource(ct);
            Task patience = Task.Delay(Patience, time, answered.Token);
            if (await Task.WhenAny(running, patience).ConfigureAwait(false) == patience && !ct.IsCancellationRequested)
            {
                sink.SendCommandFeedbackEvent(
                    invocation.Caller.ConnectionId, CommandFeedbackCode.CommandStarted, isError: false, [this.Descriptor.Name], currentTick());
            }

            await answered.CancelAsync().ConfigureAwait(false);
        }

        return await running.ConfigureAwait(false);
    }
}
