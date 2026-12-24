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

    /// <summary>Creates the lifecycle command descriptors and handlers.</summary>
    public IReadOnlyList<ISlashCommand> CreateCommands() =>
    [
        new DelegateSlashCommand(new CommandDescriptor("reload", [], "/reload", CommandPermissions.Reload), this.ExecuteReloadAsync),
        new DelegateSlashCommand(new CommandDescriptor("save", [], "/save", CommandPermissions.Save), this.ExecuteSaveAsync),
        new DelegateSlashCommand(new CommandDescriptor("stop", [], "/stop [seconds|cancel]", CommandPermissions.Stop), this.ExecuteStopAsync),
    ];

    private Task<CommandOutcome> ExecuteReloadAsync(CommandInvocation invocation, CancellationToken ct)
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

    private async Task<CommandOutcome> ExecuteSaveAsync(CommandInvocation invocation, CancellationToken ct)
    {
        await _simulationLoop.FlushDirtyPersistenceAsync(ct).ConfigureAwait(false);
        return CommandOutcome.Ok(CommandFeedbackCode.WorldSaved);
    }

    private async Task<CommandOutcome> ExecuteStopAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length > 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/stop [seconds|cancel]");
        }

        if (invocation.Args.Length == 1)
        {
            return this.ScheduleStop(invocation.Args[0]);
        }

        await _simulationLoop.FlushDirtyPersistenceAsync(ct).ConfigureAwait(false);
        _lifecycle?.RequestShutdown();
        return CommandOutcome.Ok(CommandFeedbackCode.ServerStopping);
    }

    private CommandOutcome ScheduleStop(string argument)
    {
        if (_countdown is not null && string.Equals(argument, CancelArgument, StringComparison.OrdinalIgnoreCase))
        {
            // The announcement every player gets is the answer, as for /say; the same when a stop is scheduled.
            return _countdown.Cancel()
                ? new CommandOutcome(CommandFeedbackCode.None, IsError: false)
                : CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, argument, CommandFeedbackTokens.Valid);
        }

        return _countdown is not null &&
            int.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) &&
            seconds is >= StopCountdown.MinSeconds and <= StopCountdown.MaxSeconds &&
            _countdown.Start(seconds)
                ? new CommandOutcome(CommandFeedbackCode.None, IsError: false)
                : CommandOutcome.Fail(
                    CommandFeedbackCode.InvalidArgument,
                    argument,
                    string.Create(CultureInfo.InvariantCulture, $"{StopCountdown.MinSeconds}..{StopCountdown.MaxSeconds} | {CancelArgument}"));
    }
}
