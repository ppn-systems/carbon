// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Commands.Binding;
using Carbon.Application.Commands.Moderation;
using Carbon.Application.Commands.Resolution;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Contracts.Social.Commands;
using Nalix.Rbac.Roles;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>
/// Role assignment commands (<c>/role</c>, <c>/op</c>, <c>/deop</c>) enforcing anti-escalation and live tree refresh.
/// </summary>
public sealed class RoleCommands
{
    private readonly IConnectionRoleTracker _roleTracker;
    private readonly IOnlinePlayerRoster _roster;
    private readonly IWorldAdminService _world;
    private readonly LostPrivileges _lostPrivileges;
    private readonly AccountStore _accounts;
    private readonly ICommandTreeSynchronizer? _treeSynchronizer;

    /// <summary>Initializes a new instance of the <see cref="RoleCommands"/> class.</summary>
    public RoleCommands(
        IConnectionRoleTracker roleTracker,
        IOnlinePlayerRoster roster,
        IWorldAdminService world,
        AccountStore accounts,
        ICommandTreeSynchronizer? treeSynchronizer)
    {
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
            LiveWords = () => _roleTracker.CurrentCatalog.OrderedRoleSlugs(),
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
        this.ChangeAccountRoleAsync(invocation.Caller, arguments, CarbonRoles.Operator, ct);

    private Task<CommandOutcome> ExecuteDeopAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        this.ChangeAccountRoleAsync(invocation.Caller, arguments, _roleTracker.CurrentCatalog.DefaultRoleSlug(), ct);

    private async Task<CommandOutcome> ChangeAccountRoleAsync(
        CommandCaller caller,
        CommandArguments arguments,
        string rawRoleId,
        CancellationToken ct)
    {
        string targetQuery = arguments.Word("accountOrPlayer")!;
        RbacCatalog catalog = _roleTracker.CurrentCatalog;
        if (!catalog.TryGetRole(rawRoleId, out CompiledRole? newRole) || newRole is null)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.RoleNotFound, rawRoleId);
        }

        if (!caller.CanAssign(catalog, newRole))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.TargetHigherPriority, newRole.Slug);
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

        CompiledRole targetRole = _roleTracker.ResolveEffectiveRole(account.Username, account.RoleId);
        if (!caller.CanManage(catalog, targetRole))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.TargetHigherPriority, account.Username);
        }

        _ = await _accounts.SetRoleAsync(account.Id, newRole.Slug, ct).ConfigureAwait(false);
        List<ulong> updatedConnections = [];
        _ = _roleTracker.UpdateRoleForAccount(account.Id, newRole.Slug, updatedConnections);
        for (int i = 0; i < updatedConnections.Count; i++)
        {
            ulong connId = updatedConnections[i];
            string charName = _roster.TryGetCharacterName(connId, out string foundName) ? foundName : account.Username;
            _treeSynchronizer?.SyncCommandTreeToConnection(connId, charName);
            await _lostPrivileges.EndAsync(caller.ConnectionId, connId, ct).ConfigureAwait(false);
        }

        return CommandOutcome.Ok(CommandFeedbackCode.RoleUpdated, account.Username, newRole.Slug);
    }
}
