// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Commands.Selectors;
using Carbon.Contracts.Social;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Commands.Resolution;
using Carbon.Application.Identity;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>
/// Moderation slash commands enforcing RBAC hierarchy (<c>/mute</c>, <c>/unmute</c>, <c>/kick</c>, <c>/ban</c>, <c>/unban</c>).
/// </summary>
public sealed class ModerationCommands
{
    private readonly IOnlinePlayerRoster _roster;
    private readonly IChatModerationService _chatModeration;
    private readonly IWorldAdminService _world;
    private readonly IConnectionRoleTracker _roleTracker;
    private readonly IAccountStore _accounts;
    private readonly IRememberTokenStore _rememberTokens;
    private readonly IConnectionDisconnectPort? _disconnectPort;
    private readonly KickedAccounts? _kicked;

    /// <summary>Initializes a new instance of the <see cref="ModerationCommands"/> class.</summary>
    public ModerationCommands(
        IOnlinePlayerRoster roster,
        IChatModerationService chatModeration,
        IWorldAdminService world,
        IConnectionRoleTracker roleTracker,
        IAccountStore accounts,
        IRememberTokenStore rememberTokens,
        IConnectionDisconnectPort? disconnectPort,
        KickedAccounts? kicked = null)
    {
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _chatModeration = chatModeration ?? throw new ArgumentNullException(nameof(chatModeration));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _roleTracker = roleTracker ?? throw new ArgumentNullException(nameof(roleTracker));
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _rememberTokens = rememberTokens ?? throw new ArgumentNullException(nameof(rememberTokens));
        _disconnectPort = disconnectPort;
        _kicked = kicked;
    }

    /// <summary>Creates the moderation command descriptors and handlers.</summary>
    public IReadOnlyList<ISlashCommand> CreateCommands() =>
    [
        new DelegateSlashCommand(new CommandDescriptor("mute", [], "/mute <player> [seconds]", CommandPermissions.Mute), this.ExecuteMuteAsync),
        new DelegateSlashCommand(new CommandDescriptor("unmute", [], "/unmute <player>", CommandPermissions.Unmute), this.ExecuteUnmuteAsync),
        new DelegateSlashCommand(new CommandDescriptor("kick", [], "/kick <player> [reason]", CommandPermissions.Kick), this.ExecuteKickAsync),
        new DelegateSlashCommand(new CommandDescriptor("ban", [], "/ban <accountOrPlayer> [reason]", CommandPermissions.Ban), this.ExecuteBanAsync),
        new DelegateSlashCommand(new CommandDescriptor("unban", [], "/unban <account>", CommandPermissions.Unban), this.ExecuteUnbanAsync),
    ];

    private async Task<CommandOutcome> ExecuteMuteAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/mute <player> [seconds]");
        }

        int seconds = 600;
        if (invocation.Args.Length >= 2 && (!int.TryParse(invocation.Args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out seconds) || seconds <= 0))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[1], ">0");
        }

        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            invocation.Args[0],
            missingMeansSelf: false,
            "/mute <player> [seconds]",
            ct).ConfigureAwait(false);
        if (!resolved.Succeeded)
        {
            return resolved.Error;
        }

        if (!this.TryFilterTargetsByHierarchy(invocation.Caller, resolved.Targets, invocation.Args[0], out List<OnlinePlayerEntry> allowed, out CommandOutcome denied))
        {
            return denied;
        }

        string durationText = seconds.ToString(CultureInfo.InvariantCulture);
        return await CommandTargetResolver.ForEachAsync(
            [.. allowed],
            async (target, token) =>
            {
                _ = await _chatModeration.MutePlayerAsync(target.Name, TimeSpan.FromSeconds(seconds), token).ConfigureAwait(false);
                return CommandOutcome.Ok(CommandFeedbackCode.PlayerMuted, target.Name, durationText);
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteUnmuteAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/unmute <player>");
        }

        if (TargetSelector.LooksLikeSelector(invocation.Args[0]))
        {
            CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
                invocation.Caller,
                _roster,
                _world,
                invocation.Args[0],
                missingMeansSelf: false,
                "/unmute <player>",
                ct).ConfigureAwait(false);
            if (!resolved.Succeeded)
            {
                return resolved.Error;
            }

            return await CommandTargetResolver.ForEachAsync(
                resolved.Targets,
                async (target, token) =>
                {
                    _ = await _chatModeration.UnmutePlayerAsync(target.Name, token).ConfigureAwait(false);
                    return CommandOutcome.Ok(CommandFeedbackCode.PlayerUnmuted, target.Name);
                },
                ct).ConfigureAwait(false);
        }

        if (!await _chatModeration.UnmutePlayerAsync(invocation.Args[0], ct).ConfigureAwait(false))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, invocation.Args[0]);
        }

        return CommandOutcome.Ok(CommandFeedbackCode.PlayerUnmuted, invocation.Args[0]);
    }

    private async Task<CommandOutcome> ExecuteKickAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/kick <player> [reason]");
        }

        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            invocation.Args[0],
            missingMeansSelf: false,
            "/kick <player> [reason]",
            ct).ConfigureAwait(false);
        if (!resolved.Succeeded)
        {
            return resolved.Error;
        }

        if (!this.TryFilterTargetsByHierarchy(invocation.Caller, resolved.Targets, invocation.Args[0], out List<OnlinePlayerEntry> allowed, out CommandOutcome denied))
        {
            return denied;
        }

        string reason = invocation.Args.Length >= 2 ? string.Join(' ', invocation.Args[1..]) : string.Empty;
        return await CommandTargetResolver.ForEachAsync(
            [.. allowed],
            (target, _) =>
            {
                // Marked first: the client signs in again within a second of losing the connection.
                if (_roleTracker.TryGetCaller(target.ConnectionId, target.Name, out CommandCaller? kicked) && kicked is not null)
                {
                    _kicked?.Mark(kicked.AccountId);
                    _world.ExpelAccount(kicked.AccountId);
                }

                _disconnectPort?.DisconnectSession(target.ConnectionId, reason);
                return Task.FromResult(CommandOutcome.Ok(CommandFeedbackCode.PlayerKicked, target.Name, reason));
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteBanAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/ban <accountOrPlayer> [reason]");
        }

        AccountRecord? account = await AccountTargetResolver.ResolveAsync(
            invocation.Caller,
            invocation.Args[0],
            _roster,
            _world,
            _roleTracker,
            _accounts,
            "/ban <accountOrPlayer>",
            ct).ConfigureAwait(false);
        if (account is null)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, invocation.Args[0]);
        }

        CompiledRole targetRole = _roleTracker.ResolveEffectiveRole(account.Username, account.RoleId);
        if (!invocation.Caller.CanActOn(targetRole))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.TargetHigherPriority, account.Username);
        }

        _ = await _accounts.SetBannedAsync(account.Id, true, ct).ConfigureAwait(false);
        _ = await _rememberTokens.RevokeAccountAsync(account.Id, ct).ConfigureAwait(false);

        string reason = invocation.Args.Length >= 2 ? string.Join(' ', invocation.Args[1..]) : string.Empty;
        _world.ExpelAccount(account.Id);
        List<ulong> connections = [];
        _roleTracker.CollectConnectionsForAccount(account.Id, connections);
        for (int i = 0; i < connections.Count; i++)
        {
            _disconnectPort?.DisconnectSession(connections[i], reason);
        }

        return CommandOutcome.Ok(CommandFeedbackCode.PlayerBanned, account.Username, reason);
    }

    private async Task<CommandOutcome> ExecuteUnbanAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/unban <account>");
        }

        AccountRecord? account = await _accounts.FindByUsernameAsync(invocation.Args[0].Trim().ToUpperInvariant(), ct).ConfigureAwait(false);
        if (account is null)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, invocation.Args[0]);
        }

        _ = await _accounts.SetBannedAsync(account.Id, false, ct).ConfigureAwait(false);
        return CommandOutcome.Ok(CommandFeedbackCode.PlayerUnbanned, account.Username);
    }

    private bool TryFilterTargetsByHierarchy(
        CommandCaller caller,
        OnlinePlayerEntry[] targets,
        string fallbackName,
        out List<OnlinePlayerEntry> allowed,
        out CommandOutcome denied)
    {
        allowed = new List<OnlinePlayerEntry>(targets.Length);
        string? skippedProtected = null;
        for (int i = 0; i < targets.Length; i++)
        {
            OnlinePlayerEntry entry = targets[i];
            CompiledRole targetRole = _roleTracker.ResolveConnectionRole(entry.ConnectionId);
            if (!caller.CanActOn(targetRole))
            {
                skippedProtected ??= entry.Name;
                continue;
            }

            allowed.Add(entry);
        }

        if (allowed.Count == 0)
        {
            denied = CommandOutcome.Fail(CommandFeedbackCode.TargetHigherPriority, skippedProtected ?? fallbackName);
            return false;
        }

        denied = default;
        return true;
    }
}
