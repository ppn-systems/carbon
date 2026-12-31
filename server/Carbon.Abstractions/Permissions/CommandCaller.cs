// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Rbac.Policies;
using Nalix.Rbac.Roles;

namespace Carbon.Abstractions.Permissions;

/// <summary>
/// Security context describing the issuer of a slash command (in-game player or dedicated server console, ADR-065, ADR-219).
/// </summary>
public sealed class CommandCaller
{
    /// <summary>Initializes a new instance of the <see cref="CommandCaller"/> class.</summary>
    public CommandCaller(
        ulong connectionId,
        Guid accountId,
        string characterName,
        CompiledRole role,
        bool isConsole = false)
    {
        ArgumentNullException.ThrowIfNull(role);
        this.ConnectionId = connectionId;
        this.AccountId = accountId;
        this.CharacterName = characterName ?? string.Empty;
        this.Role = role;
        this.IsConsole = isConsole;
    }

    /// <summary>Gets the connection identifier, or <c>0</c> for console commands.</summary>
    public ulong ConnectionId { get; }

    /// <summary>Gets the authenticated account identifier, or <see cref="Guid.Empty"/> for console commands.</summary>
    public Guid AccountId { get; }

    /// <summary>Gets the active character name (or <c>"CONSOLE"</c>).</summary>
    public string CharacterName { get; }

    /// <summary>Gets the caller's compiled RBAC role.</summary>
    public CompiledRole Role { get; }

    /// <summary>Gets whether the command was entered via the dedicated server console (<c>stdin</c>).</summary>
    public bool IsConsole { get; }

    /// <summary>Creates a console caller holding unconditional Owner authority.</summary>
    public static CommandCaller CreateConsole(CompiledRole ownerRole) =>
        new(0UL, Guid.Empty, "CONSOLE", ownerRole, isConsole: true);

    /// <summary>Returns whether this caller holds <paramref name="permissionNode"/>.</summary>
    public bool HasGrant(string permissionNode) =>
        this.IsConsole || this.Role.HasGrant(permissionNode);

    /// <summary>
    /// The one rule of rank (ADR-137): whoever changes somebody's standing outranks the target's role, and the role
    /// handed out, strictly. The console outranks all.
    /// </summary>
    public bool Outranks(CompiledRole role)
    {
        ArgumentNullException.ThrowIfNull(role);
        return this.IsConsole || this.Role.Priority > role.Priority;
    }

    /// <summary>
    /// Returns whether this caller may assign or revoke <paramref name="targetRole"/> via <see cref="RbacHierarchyPolicy.CanAssignRole"/>,
    /// blocking both vertical and lateral privilege escalation (ADR-219).
    /// </summary>
    public bool CanAssign(RbacCatalog catalog, CompiledRole targetRole)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(targetRole);
        if (this.IsConsole)
        {
            return true;
        }

        RbacPrincipal? principal = this.CompilePrincipal(catalog);
        return principal is not null && RbacHierarchyPolicy.CanAssignRole(principal, targetRole);
    }

    /// <summary>
    /// Returns whether this caller may moderate a target holding <paramref name="targetRole"/> via
    /// <see cref="RbacHierarchyPolicy.HasStrictPriorityAuthority"/> (ADR-137, ADR-219).
    /// </summary>
    public bool CanManage(RbacCatalog catalog, CompiledRole targetRole)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(targetRole);
        if (this.IsConsole)
        {
            return true;
        }

        RbacPrincipal? principal = this.CompilePrincipal(catalog);
        return principal is not null && RbacHierarchyPolicy.HasStrictPriorityAuthority(principal, targetRole.Priority);
    }

    private RbacPrincipal? CompilePrincipal(RbacCatalog catalog) =>
        catalog.CompilePrincipal(
            this.AccountId.ToString("N"),
            [new RoleAssignment(this.Role.Slug)],
            DateTimeOffset.UtcNow,
            epoch: 1UL);
}
