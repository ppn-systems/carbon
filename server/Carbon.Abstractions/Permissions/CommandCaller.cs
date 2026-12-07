// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Permissions;

/// <summary>
/// Security context describing the issuer of a slash command (in-game player or dedicated server console, ADR-065).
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

    /// <summary>Gets the effective priority rank (<see cref="int.MaxValue"/> for dedicated console).</summary>
    public int EffectivePriority => this.IsConsole ? int.MaxValue : this.Role.Priority;

    /// <summary>Creates a console caller holding unconditional Owner authority.</summary>
    public static CommandCaller CreateConsole(CompiledRole ownerRole) =>
        new(0UL, Guid.Empty, "CONSOLE", ownerRole, isConsole: true);

    /// <summary>Returns whether this caller holds <paramref name="permissionNode"/>.</summary>
    public bool HasPermission(string permissionNode) =>
        this.IsConsole || this.Role.HasPermission(permissionNode);

    /// <summary>Returns whether this caller strictly outranks <paramref name="targetRole"/> for moderation actions.</summary>
    public bool CanActOn(CompiledRole targetRole)
    {
        ArgumentNullException.ThrowIfNull(targetRole);
        return this.EffectivePriority > targetRole.Priority;
    }

    /// <summary>Returns whether this caller is authorized to assign or revoke <paramref name="targetRole"/>.</summary>
    public bool CanAssign(CompiledRole targetRole)
    {
        ArgumentNullException.ThrowIfNull(targetRole);
        return this.EffectivePriority >= targetRole.Priority;
    }
}
