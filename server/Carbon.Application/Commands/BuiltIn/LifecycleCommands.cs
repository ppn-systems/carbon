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

    /// <summary>Initializes a new instance of the <see cref="LifecycleCommands"/> class.</summary>
    public LifecycleCommands(
        IWorldSimulationLoop simulationLoop,
        IConnectionRoleTracker roleTracker,
        IServerLifecyclePort? lifecycle,
        ICommandTreeSynchronizer? treeSynchronizer)
    {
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
        new DelegateSlashCommand(new CommandDescriptor("stop", [], "/stop", CommandPermissions.Stop), this.ExecuteStopAsync),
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
        await _simulationLoop.FlushDirtyPersistenceAsync(ct).ConfigureAwait(false);
        _lifecycle?.RequestShutdown();
        return CommandOutcome.Ok(CommandFeedbackCode.ServerStopping);
    }
}
