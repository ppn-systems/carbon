// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Social;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Commands.Resolution;
using Carbon.Application.Commands.Binding;
using Carbon.Application.Commands.Moderation;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>
/// Role assignment commands (<c>/role</c>, <c>/op</c>, <c>/deop</c>) enforcing anti-escalation and live tree refresh.
/// </summary>
public sealed class RoleCommands
{
    private readonly ICommandAuthorization _authorization;
    private readonly IConnectionRoleTracker _roleTracker;
    private readonly IOnlinePlayerRoster _roster;
    private readonly IWorldAdminService _world;
    private readonly LostPrivileges _lostPrivileges;
    private readonly IAccountStore _accounts;
    private readonly ICommandTreeSynchronizer? _treeSynchronizer;

    /// <summary>Initializes a new instance of the <see cref="RoleCommands"/> class.</summary>
    public RoleCommands(
        ICommandAuthorization authorization,
        IConnectionRoleTracker roleTracker,
        IOnlinePlayerRoster roster,
        IWorldAdminService world,
        IAccountStore accounts,
        ICommandTreeSynchronizer? treeSynchronizer)
    {
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _roleTracker = roleTracker ?? throw new ArgumentNullException(nameof(roleTracker));
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _lostPrivileges = new LostPrivileges(roleTracker, world);
        _treeSynchronizer = treeSynchronizer;
    }

    /// <summary>Creates the role-management commands.</summary>
    internal IReadOnlyList<ISlashCommand> CreateCommands(CommandBinder binder)
    {
        CommandParameter target = CommandParameter.Required("accountOrPlayer", CommandArgumentKind.Player);
        CommandParameter role = CommandParameter.Required("roleId", CommandArgumentKind.None) with
        {
            LiveWords = () => _authorization.CurrentCatalog.RoleIds,
        };

        return
        [
            new BuiltInSlashCommand(binder, "role", CommandPermissions.Role, new CommandGrammar([target, role]), this.ExecuteRoleAsync),
            new BuiltInSlashCommand(binder, "op", CommandPermissions.Op, new CommandGrammar([target]), this.ExecuteOpAsync),
            new BuiltInSlashCommand(binder, "deop", CommandPermissions.Deop, new CommandGrammar([target]), this.ExecuteDeopAsync),
        ];
    }

    private Task<CommandOutcome> ExecuteRoleAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        this.ChangeAccountRoleAsync(invocation.Caller, arguments, arguments.Word("roleId")!, ct);

    private Task<CommandOutcome> ExecuteOpAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        this.ChangeAccountRoleAsync(invocation.Caller, arguments, _authorization.CurrentCatalog.OperatorRoleId, ct);

    private Task<CommandOutcome> ExecuteDeopAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        this.ChangeAccountRoleAsync(invocation.Caller, arguments, _authorization.CurrentCatalog.DefaultRoleId, ct);

    private async Task<CommandOutcome> ChangeAccountRoleAsync(
        CommandCaller caller,
        CommandArguments arguments,
        string rawRoleId,
        CancellationToken ct)
    {
        string targetQuery = arguments.Word("accountOrPlayer")!;
        IRoleCatalog catalog = _authorization.CurrentCatalog;
        if (!catalog.TryGetRole(rawRoleId, out CompiledRole? newRole) || newRole is null)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.RoleNotFound, rawRoleId);
        }

        if (!caller.Outranks(newRole))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.TargetHigherPriority, newRole.Id);
        }

        AccountTargetResolver.Outcome target = await AccountTargetResolver.ResolveAsync(
            caller,
            targetQuery,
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

        if (!caller.Outranks(_roleTracker.ResolveEffectiveRole(account.Username, account.RoleId)))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.TargetHigherPriority, account.Username);
        }

        _ = await _accounts.SetRoleAsync(account.Id, newRole.Id, ct).ConfigureAwait(false);
        List<ulong> updatedConnections = [];
        _ = _roleTracker.UpdateRoleForAccount(account.Id, newRole.Id, updatedConnections);
        for (int i = 0; i < updatedConnections.Count; i++)
        {
            ulong connId = updatedConnections[i];
            string charName = _roster.TryGetCharacterName(connId, out string foundName) ? foundName : account.Username;
            _treeSynchronizer?.SyncCommandTreeToConnection(connId, charName);
            await _lostPrivileges.EndAsync(caller.ConnectionId, connId, ct).ConfigureAwait(false);
        }

        return CommandOutcome.Ok(CommandFeedbackCode.RoleUpdated, account.Username, newRole.Id);
    }
}
