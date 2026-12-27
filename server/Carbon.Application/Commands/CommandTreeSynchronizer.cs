// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;

namespace Carbon.Application.Commands;

/// <summary>
/// Builds and pushes permission-filtered <see cref="Contracts.Social.Commands.S2C.CommandTreeChangedEvent"/> snapshots (ADR-065).
/// </summary>
public sealed class CommandTreeSynchronizer : ICommandTreeSynchronizer
{
    private readonly Func<IReadOnlyList<ISlashCommand>> _getCommands;
    private readonly ICommandAuthorization _authorization;
    private readonly IConnectionRoleTracker _roleTracker;
    private readonly IOnlinePlayerRoster _roster;
    private readonly ICommandOutboundSink _outboundSink;

    /// <summary>Initializes a new instance of the <see cref="CommandTreeSynchronizer"/> class.</summary>
    public CommandTreeSynchronizer(
        Func<IReadOnlyList<ISlashCommand>> getCommands,
        ICommandAuthorization authorization,
        IConnectionRoleTracker roleTracker,
        IOnlinePlayerRoster roster,
        ICommandOutboundSink outboundSink)
    {
        _getCommands = getCommands ?? throw new ArgumentNullException(nameof(getCommands));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _roleTracker = roleTracker ?? throw new ArgumentNullException(nameof(roleTracker));
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _outboundSink = outboundSink ?? throw new ArgumentNullException(nameof(outboundSink));
    }

    /// <summary>Builds the permission-filtered <c>CommandTreeChangedEvent</c> wire entries visible to <paramref name="caller"/>.</summary>
    public string[] BuildCommandTree(CommandCaller caller)
    {
        ArgumentNullException.ThrowIfNull(caller);
        IReadOnlyList<ISlashCommand> ordered = _getCommands();
        List<string> entries = new(ordered.Count);
        for (int i = 0; i < ordered.Count; i++)
        {
            CommandDescriptor desc = ordered[i].Descriptor;
            if (desc.IsOpenTo(caller, _authorization))
            {
                entries.Add(desc.ToWireEntry());
            }
        }

        return [.. entries];
    }

    /// <summary>Pushes filtered <see cref="Contracts.Social.Commands.S2C.CommandTreeChangedEvent"/> to one connection if online.</summary>
    public void SyncCommandTreeToConnection(ulong connectionId, string characterName)
    {
        if (!_roleTracker.TryGetCaller(connectionId, characterName, out CommandCaller? caller) || caller is null)
        {
            return;
        }

        _outboundSink.SendCommandTree(connectionId, this.BuildCommandTree(caller));
    }

    /// <summary>Pushes refreshed <see cref="Contracts.Social.Commands.S2C.CommandTreeChangedEvent"/> entries to every active connection.</summary>
    public void BroadcastCommandTrees()
    {
        List<OnlinePlayerEntry> players = [];
        _roster.CollectOnlinePlayers(players);
        for (int i = 0; i < players.Count; i++)
        {
            OnlinePlayerEntry entry = players[i];
            if (_roleTracker.TryGetCaller(entry.ConnectionId, entry.Name, out CommandCaller? caller) && caller is not null)
            {
                _outboundSink.SendCommandTree(entry.ConnectionId, this.BuildCommandTree(caller));
            }
        }
    }
}
