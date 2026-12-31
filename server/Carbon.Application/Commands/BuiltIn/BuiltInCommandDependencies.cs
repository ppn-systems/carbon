// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Modding;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Identity.Security;
using Carbon.Application.Modding;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Configuration.Modding.Scripting.Ports;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>
/// Composition-root dependencies used by <see cref="BuiltInCommandCatalog"/> when wiring the built-in slash command engine (ADR-065).
/// </summary>
public sealed class BuiltInCommandDependencies
{
    /// <summary>Gets what operators ask of the worlds.</summary>
    public required IWorldAdminService World { get; init; }

    /// <summary>Gets the tick the worlds run on.</summary>
    public required IWorldSimulationLoop Loop { get; init; }

    /// <summary>Gets the measures of the world a player enters.</summary>
    public required IWorldSessionGateway Sessions { get; init; }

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
    public required AccountStore Accounts { get; init; }

    /// <summary>Gets the remember-token store revoked on account bans.</summary>
    public required RememberTokenStore RememberTokens { get; init; }

    /// <summary>Gets the recent chat lines <c>/report</c> writes; without them or <see cref="Notices"/> there is no <c>/report</c>.</summary>
    public IChatEvidence? ChatEvidence { get; init; }

    /// <summary>Gets the system lines <c>/report</c> sends to moderators.</summary>
    public ISystemNoticeService? Notices { get; init; }

    /// <summary>Gets optional logger for command audit entries.</summary>
    public ILogger? Logger { get; init; }

    /// <summary>Gets the time source used for rate limiting.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>Gets optional port disconnecting a live connection (used by <c>/kick</c> and <c>/ban</c>).</summary>
    public IConnectionDisconnectPort? DisconnectPort { get; init; }

    /// <summary>Gets the marks <c>/kick</c> leaves for the sign-in to refuse.</summary>
    public KickedAccounts? Kicked { get; init; }

    /// <summary>Gets optional operational lifecycle port used by <c>/reload</c> and <c>/stop</c>.</summary>
    public IServerLifecyclePort? ServerLifecycle { get; init; }

    /// <summary>Gets the announced shutdown behind <c>/stop &lt;seconds&gt;</c>.</summary>
    public StopCountdown? StopCountdown { get; init; }

    /// <summary>Gets the numbers <c>/status</c> prints.</summary>
    public IServerStatusPort? ServerStatus { get; init; }

    /// <summary>Gets the database backup <c>/backup</c> writes.</summary>
    public IServerBackupPort? ServerBackup { get; init; }

    /// <summary>Gets optional catalog exposing loaded community mod packs for <c>/mods</c> (ADR-069).</summary>
    public IModCatalog? ModCatalog { get; init; }

    /// <summary>Gets optional declarative mod script runtime registering custom <c>on_command</c> handlers (ADR-069).</summary>
    public IScriptRuntime? ModScripts { get; init; }

    /// <summary>Gets optional server execution bridge used by mod script commands (ADR-069).</summary>
    public IScriptContext? ModScriptContext { get; init; }

    /// <summary>Gets the chance of mod script rules; without it no mod command is registered.</summary>
    public ModScriptRolls? ModScriptRolls { get; init; }
}
