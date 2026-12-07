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

namespace Carbon.Application.Commands.Handlers;

/// <summary>
/// Server operational lifecycle commands (<c>/reload</c>, <c>/save</c>, <c>/stop</c>).
/// </summary>
public sealed class LifecycleCommands
{
    private readonly IWorldSimulationLoop _simulationLoop;
    private readonly IConnectionRoleTracker _roleTracker;
    private readonly Func<(bool Ok, uint ManifestVersion)>? _reloadConfig;
    private readonly Action? _requestShutdown;
    private readonly Action? _broadcastCommandTrees;

    /// <summary>Initializes a new instance of the <see cref="LifecycleCommands"/> class.</summary>
    public LifecycleCommands(
        IWorldSimulationLoop simulationLoop,
        IConnectionRoleTracker roleTracker,
        Func<(bool Ok, uint ManifestVersion)>? reloadConfig,
        Action? requestShutdown,
        Action? broadcastCommandTrees)
    {
        _simulationLoop = simulationLoop ?? throw new ArgumentNullException(nameof(simulationLoop));
        _roleTracker = roleTracker ?? throw new ArgumentNullException(nameof(roleTracker));
        _reloadConfig = reloadConfig;
        _requestShutdown = requestShutdown;
        _broadcastCommandTrees = broadcastCommandTrees;
    }

    /// <summary>Creates the lifecycle command descriptors and handlers.</summary>
    public IReadOnlyList<ISlashCommand> CreateCommands() =>
    [
        new DelegateSlashCommand(new CommandDescriptor("reload", [], "/reload", "command.reload"), this.ExecuteReloadAsync),
        new DelegateSlashCommand(new CommandDescriptor("save", [], "/save", "command.save"), this.ExecuteSaveAsync),
        new DelegateSlashCommand(new CommandDescriptor("stop", [], "/stop", "command.stop"), this.ExecuteStopAsync),
    ];

    private Task<CommandOutcome> ExecuteReloadAsync(CommandInvocation invocation, CancellationToken ct)
    {
        uint version = 0U;
        if (_reloadConfig is not null)
        {
            (_, version) = _reloadConfig();
        }

        _roleTracker.RefreshAllConnectionLevels();
        _broadcastCommandTrees?.Invoke();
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
        _requestShutdown?.Invoke();
        return CommandOutcome.Ok(CommandFeedbackCode.ServerStopping);
    }
}
