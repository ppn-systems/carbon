// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Commands.Audit;
using Carbon.Application.Commands.Binding;
using Carbon.Application.Commands.Moderation;
using Carbon.Application.Commands.Resolution;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Identity.Security;
using Carbon.Contracts.Social.Commands;
using Nalix.Rbac.Roles;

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
    private readonly AccountStore _accounts;
    private readonly AccountBan _ban;
    private readonly CommandAuditLogger _audit;
    private readonly IConnectionDisconnectPort? _disconnectPort;
    private readonly KickedAccounts? _kicked;

    /// <summary>Initializes a new instance of the <see cref="ModerationCommands"/> class.</summary>
    internal ModerationCommands(
        IOnlinePlayerRoster roster,
        IChatModerationService chatModeration,
        IWorldAdminService world,
        IConnectionRoleTracker roleTracker,
        AccountStore accounts,
        AccountBan ban,
        IConnectionDisconnectPort? disconnectPort,
        CommandAuditLogger audit,
        KickedAccounts? kicked = null)
    {
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _chatModeration = chatModeration ?? throw new ArgumentNullException(nameof(chatModeration));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _roleTracker = roleTracker ?? throw new ArgumentNullException(nameof(roleTracker));
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _ban = ban ?? throw new ArgumentNullException(nameof(ban));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _disconnectPort = disconnectPort;
        _kicked = kicked;
    }

    /// <summary>Creates the moderation commands.</summary>
    internal IReadOnlyList<ISlashCommand> CreateCommands(CommandBinder binder)
    {
        CommandParameter player = CommandParameter.Required("player", CommandArgumentKind.Players);
        CommandParameter reason = CommandParameter.Optional("reason", CommandArgumentKind.Text);

        return
        [
            new BuiltInSlashCommand(binder, "mute", CommandPermissions.Mute, new CommandGrammar(
                [player, CommandParameter.Optional("seconds", CommandArgumentKind.Number, MuteSeconds())]), this.ExecuteMuteAsync),
            new BuiltInSlashCommand(binder, "unmute", CommandPermissions.Unmute, new CommandGrammar([player]), this.ExecuteUnmuteAsync),
            new BuiltInSlashCommand(binder, "kick", CommandPermissions.Kick, new CommandGrammar([player, reason]), this.ExecuteKickAsync),
            new BuiltInSlashCommand(binder, "ban", CommandPermissions.Ban, new CommandGrammar(
                [CommandParameter.Required("accountOrPlayer", CommandArgumentKind.Player), reason]), this.ExecuteBanAsync),
            new BuiltInSlashCommand(binder, "unban", CommandPermissions.Unban, new CommandGrammar(
                [CommandParameter.Required("account", CommandArgumentKind.Account)]), this.ExecuteUnbanAsync),
        ];
    }

    private static ArgumentReader MuteSeconds() => new(
        static word => int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
        static (word, _) => int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seconds) && seconds > 0
            ? seconds
            : null,
        static _ => ">0");

    private async Task<CommandOutcome> ExecuteMuteAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        string query = arguments.Word("player")!;
        int seconds = arguments.ValueOr("seconds", 600);
        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            query,
            missingMeansSelf: false,
            arguments.ConsoleUsage,
            ct).ConfigureAwait(false);
        if (!resolved.Succeeded)
        {
            return resolved.Error;
        }

        if (!this.TryFilterTargetsByHierarchy(invocation.Caller, resolved.Targets, query, out List<OnlinePlayerEntry> allowed, out CommandOutcome denied))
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

    private async Task<CommandOutcome> ExecuteUnmuteAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        string query = arguments.Word("player")!;
        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            query,
            missingMeansSelf: false,
            arguments.ConsoleUsage,
            ct).ConfigureAwait(false);
        if (!resolved.Succeeded)
        {
            return resolved.Error;
        }

        if (!this.TryFilterTargetsByHierarchy(invocation.Caller, resolved.Targets, query, out List<OnlinePlayerEntry> allowed, out CommandOutcome denied))
        {
            return denied;
        }

        return await CommandTargetResolver.ForEachAsync(
            [.. allowed],
            async (target, token) =>
            {
                _ = await _chatModeration.UnmutePlayerAsync(target.Name, token).ConfigureAwait(false);
                return CommandOutcome.Ok(CommandFeedbackCode.PlayerUnmuted, target.Name);
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteKickAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        string query = arguments.Word("player")!;
        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            query,
            missingMeansSelf: false,
            arguments.ConsoleUsage,
            ct).ConfigureAwait(false);
        if (!resolved.Succeeded)
        {
            return resolved.Error;
        }

        if (!this.TryFilterTargetsByHierarchy(invocation.Caller, resolved.Targets, query, out List<OnlinePlayerEntry> allowed, out CommandOutcome denied))
        {
            return denied;
        }

        string reason = arguments.Word("reason") ?? string.Empty;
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

    private async Task<CommandOutcome> ExecuteBanAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        AccountTargetResolver.Outcome target = await AccountTargetResolver.ResolveAsync(
            invocation.Caller,
            arguments.Word("accountOrPlayer")!,
            _roster,
            _world,
            _roleTracker,
            _accounts,
            arguments.ConsoleUsage,
            ct).ConfigureAwait(false);
        if (target.Account is not { } account)
        {
            return target.Refusal;
        }

        if (!this.Outranks(invocation.Caller, account))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.TargetHigherPriority, account.Username);
        }

        string reason = arguments.Word("reason") ?? string.Empty;
        IReadOnlyList<string> lost = await _ban.RunAsync(
            account.Id,
            reason,
            ex => _audit.LogFailure(ex, invocation.RawText, invocation.Caller.CharacterName),
            ct).ConfigureAwait(false);

        // Without the flag nobody is banned, whatever else went through.
        List<CommandOutcome> lines = [.. lost.Select(step => CommandOutcome.Fail(CommandFeedbackCode.BanStepFailed, account.Username, step))];
        CommandOutcome answer = CommandOutcome.Ok(CommandFeedbackCode.PlayerBanned, account.Username, reason);
        if (lost.Contains(CommandFeedbackTokens.BanFlag))
        {
            answer = lines[0];
            lines.RemoveAt(0);
        }

        return lines.Count > 0 ? answer.WithAdditionalLines(lines) : answer;
    }

    private async Task<CommandOutcome> ExecuteUnbanAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        string query = arguments.Word("account")!;
        AccountRecord? account = await _accounts.FindByUsernameAsync(query.Trim().ToUpperInvariant(), ct).ConfigureAwait(false);
        if (account is null)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, query);
        }

        if (!this.Outranks(invocation.Caller, account))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.TargetHigherPriority, account.Username);
        }

        _ = await _accounts.SetBannedAsync(account.Id, false, ct).ConfigureAwait(false);
        return CommandOutcome.Ok(CommandFeedbackCode.PlayerUnbanned, account.Username);
    }

    private bool Outranks(CommandCaller caller, AccountRecord account) =>
        caller.CanManage(_roleTracker.CurrentCatalog, _roleTracker.ResolveEffectiveRole(account.Username, account.RoleId));

    private bool TryFilterTargetsByHierarchy(
        CommandCaller caller,
        OnlinePlayerEntry[] targets,
        string fallbackName,
        out List<OnlinePlayerEntry> allowed,
        out CommandOutcome denied)
    {
        RbacCatalog catalog = _roleTracker.CurrentCatalog;
        allowed = new List<OnlinePlayerEntry>(targets.Length);
        string? skippedProtected = null;
        for (int i = 0; i < targets.Length; i++)
        {
            OnlinePlayerEntry entry = targets[i];
            CompiledRole targetRole = _roleTracker.ResolveConnectionRole(entry.ConnectionId);
            if (!caller.CanManage(catalog, targetRole))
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
