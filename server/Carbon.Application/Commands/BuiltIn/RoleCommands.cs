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
        _treeSynchronizer = treeSynchronizer;
    }

    /// <summary>Creates the role-management command descriptors and handlers.</summary>
    public IReadOnlyList<ISlashCommand> CreateCommands() =>
    [
        new DelegateSlashCommand(new CommandDescriptor("role", [], "/role <accountOrPlayer> <roleId>", CommandPermissions.Role), this.ExecuteRoleAsync),
        new DelegateSlashCommand(new CommandDescriptor("op", [], "/op <accountOrPlayer>", CommandPermissions.Op), this.ExecuteOpAsync),
        new DelegateSlashCommand(new CommandDescriptor("deop", [], "/deop <accountOrPlayer>", CommandPermissions.Deop), this.ExecuteDeopAsync),
    ];

    private Task<CommandOutcome> ExecuteRoleAsync(CommandInvocation invocation, CancellationToken ct) =>
        invocation.Args.Length < 2
            ? Task.FromResult(CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/role <accountOrPlayer> <roleId>"))
            : this.ChangeAccountRoleAsync(invocation.Caller, invocation.Args[0], invocation.Args[1], ct);

    private Task<CommandOutcome> ExecuteOpAsync(CommandInvocation invocation, CancellationToken ct) =>
        invocation.Args.Length < 1
            ? Task.FromResult(CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/op <accountOrPlayer>"))
            : this.ChangeAccountRoleAsync(invocation.Caller, invocation.Args[0], _authorization.CurrentCatalog.OperatorRoleId, ct);

    private Task<CommandOutcome> ExecuteDeopAsync(CommandInvocation invocation, CancellationToken ct) =>
        invocation.Args.Length < 1
            ? Task.FromResult(CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/deop <accountOrPlayer>"))
            : this.ChangeAccountRoleAsync(invocation.Caller, invocation.Args[0], _authorization.CurrentCatalog.DefaultRoleId, ct);

    private async Task<CommandOutcome> ChangeAccountRoleAsync(
        CommandCaller caller,
        string targetQuery,
        string rawRoleId,
        CancellationToken ct)
    {
        IRoleCatalog catalog = _authorization.CurrentCatalog;
        if (!catalog.TryGetRole(rawRoleId, out CompiledRole? newRole) || newRole is null)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.RoleNotFound, rawRoleId);
        }

        if (!caller.CanAssign(newRole))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.TargetHigherPriority, newRole.Id);
        }

        AccountRecord? account = await AccountTargetResolver.ResolveAsync(
            caller,
            targetQuery,
            _roster,
            _world,
            _roleTracker,
            _accounts,
            "/role <accountOrPlayer> <roleId>",
            ct).ConfigureAwait(false);
        if (account is null)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, targetQuery);
        }

        CompiledRole currentRole = _roleTracker.ResolveEffectiveRole(account.Username, account.RoleId);
        if (account.Id != caller.AccountId && !caller.CanActOn(currentRole))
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
            if (!newRole.HasPermission(CommandPermissions.GameMode))
            {
                _ = await _world.SubmitAdminActionAsync(
                    new WorldAdminRequest(WorldAdminActionKind.SetGameMode, caller.ConnectionId, TargetConnectionId: connId, IntArg0: 0L, BoolArg: false),
                    ct: ct).ConfigureAwait(false);
            }
        }

        return CommandOutcome.Ok(CommandFeedbackCode.RoleUpdated, account.Username, newRole.Id);
    }
}
