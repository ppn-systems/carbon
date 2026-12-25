// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World;
using Carbon.Contracts.Social;
using Carbon.Application.Commands.Binding;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>
/// Server operational lifecycle commands (<c>/reload</c>, <c>/save</c>, <c>/stop</c>).
/// </summary>
public sealed class LifecycleCommands
{
    private readonly IWorldSimulationLoop _simulationLoop;
    private readonly IConnectionRoleTracker _roleTracker;
    private readonly IServerLifecyclePort? _lifecycle;
    private readonly ICommandTreeSynchronizer? _treeSynchronizer;

    private const string CancelArgument = "cancel";

    private readonly StopCountdown? _countdown;

    /// <summary>Initializes a new instance of the <see cref="LifecycleCommands"/> class.</summary>
    public LifecycleCommands(
        IWorldSimulationLoop simulationLoop,
        IConnectionRoleTracker roleTracker,
        IServerLifecyclePort? lifecycle,
        ICommandTreeSynchronizer? treeSynchronizer,
        StopCountdown? countdown = null)
    {
        _countdown = countdown;
        _simulationLoop = simulationLoop ?? throw new ArgumentNullException(nameof(simulationLoop));
        _roleTracker = roleTracker ?? throw new ArgumentNullException(nameof(roleTracker));
        _lifecycle = lifecycle;
        _treeSynchronizer = treeSynchronizer;
    }

    /// <summary>Creates the lifecycle commands.</summary>
    internal IReadOnlyList<ISlashCommand> CreateCommands(CommandBinder binder) =>
    [
        new BuiltInSlashCommand(binder, "reload", CommandPermissions.Reload, CommandGrammar.Bare, this.ExecuteReloadAsync),
        new BuiltInSlashCommand(binder, "save", CommandPermissions.Save, CommandGrammar.Bare, this.ExecuteSaveAsync),
        new BuiltInSlashCommand(binder, "stop", CommandPermissions.Stop, new CommandGrammar(
            [
                CommandParameter.Optional("seconds", CommandArgumentKind.Number, ArgumentReaders.StopDelay(CancelArgument))
                    with { Words = [CancelArgument] },
            ]), this.ExecuteStopAsync),
    ];

    private Task<CommandOutcome> ExecuteReloadAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        uint version = 0U;
        if (_lifecycle is not null)
        {
            (bool ok, version, string refused) = _lifecycle.ReloadConfig();
            if (!ok)
            {
                return Task.FromResult(CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, refused, CommandFeedbackTokens.Valid));
            }
        }

        _roleTracker.RefreshAllConnectionLevels();
        _treeSynchronizer?.BroadcastCommandTrees();
        return Task.FromResult(CommandOutcome.Ok(CommandFeedbackCode.ConfigReloaded, version.ToString(CultureInfo.InvariantCulture)));
    }

    private async Task<CommandOutcome> ExecuteSaveAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        await _simulationLoop.FlushDirtyPersistenceAsync(ct).ConfigureAwait(false);
        return CommandOutcome.Ok(CommandFeedbackCode.WorldSaved);
    }

    private async Task<CommandOutcome> ExecuteStopAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        if (arguments.Word("seconds") is { } delay)
        {
            return this.ScheduleStop(delay);
        }

        await _simulationLoop.FlushDirtyPersistenceAsync(ct).ConfigureAwait(false);
        _lifecycle?.RequestShutdown();
        return CommandOutcome.Ok(CommandFeedbackCode.ServerStopping);
    }

    // The word has been read by the binder: a delay in range, or the word that cancels.
    private CommandOutcome ScheduleStop(string argument)
    {
        bool done = _countdown is not null &&
            (string.Equals(argument, CancelArgument, StringComparison.OrdinalIgnoreCase)
                ? _countdown.Cancel()
                : _countdown.Start(int.Parse(argument, NumberStyles.None, CultureInfo.InvariantCulture)));

        // The announcement every player gets is the answer, as for /say; the same when a stop is cancelled.
        return done
            ? new CommandOutcome(CommandFeedbackCode.None, IsError: false)
            : CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, argument, CommandFeedbackTokens.Valid);
    }
}
