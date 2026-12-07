// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Commands;

/// <summary>
/// Composition-root dependencies used by <see cref="BuiltInCommandCatalog"/> when wiring the built-in slash command engine (ADR-065).
/// </summary>
public sealed class BuiltInCommandDependencies
{
    /// <summary>Gets the authoritative world or multi-world directory.</summary>
    public required IAuthoritativeWorld World { get; init; }

    /// <summary>Gets optional multi-world transfer port (implemented only by multi-world coordinators).</summary>
    public IWorldZoneTransferService? ZoneTransfer { get; init; }

    /// <summary>Gets the read-only online player roster.</summary>
    public required IOnlinePlayerRoster Roster { get; init; }

    /// <summary>Gets the chat moderation and broadcast port.</summary>
    public required IChatModerationService ChatModeration { get; init; }

    /// <summary>Gets the outbound command/tree sink.</summary>
    public required ICommandOutboundSink OutboundSink { get; init; }

    /// <summary>Gets the lock-free RBAC catalog evaluator.</summary>
    public required ICommandAuthorization Authorization { get; init; }

    /// <summary>Gets the live connection role tracker.</summary>
    public required IConnectionRoleTracker RoleTracker { get; init; }

    /// <summary>Gets the account store for persistence updates (<c>/ban</c>, <c>/role</c>).</summary>
    public required IAccountStore Accounts { get; init; }

    /// <summary>Gets the remember-token store revoked on account bans.</summary>
    public required IRememberTokenStore RememberTokens { get; init; }

    /// <summary>Gets optional logger for command audit entries.</summary>
    public ILogger? Logger { get; init; }

    /// <summary>Gets the time source used for rate limiting.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>Gets optional delegate disconnecting a live connection (used by <c>/kick</c> and <c>/ban</c>).</summary>
    public Action<ulong, string>? DisconnectConnection { get; init; }

    /// <summary>Gets optional delegate reloading <c>roles.json</c> and game config documents (<c>/reload</c>).</summary>
    public Func<(bool Ok, uint ManifestVersion)>? ReloadConfig { get; init; }

    /// <summary>Gets optional delegate triggering clean host shutdown (<c>/stop</c>).</summary>
    public Action? RequestShutdown { get; init; }
}
