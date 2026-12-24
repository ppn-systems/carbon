// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Abstractions.Permissions;

/// <summary>
/// Read-only view of compiled RBAC roles loaded from <c>resources/config/roles.json</c> (ADR-065).
/// </summary>
public interface IRoleCatalog
{
    /// <summary>Gets the default role assigned to normal multiplayer accounts.</summary>
    string DefaultRoleId { get; }

    /// <summary>Gets the role assigned to the local player when singleplayer <c>allow_cheats</c> is enabled.</summary>
    string SingleplayerCheatsRoleId { get; }

    /// <summary>Gets the canonical role identifier assigned by <c>/op</c>.</summary>
    string OperatorRoleId { get; }

    /// <summary>Gets the canonical highest-privilege owner role identifier.</summary>
    string OwnerRoleId { get; }

    /// <summary>Gets every compiled role sorted or keyed by canonical identifier.</summary>
    IReadOnlyCollection<CompiledRole> Roles { get; }

    /// <summary>Looks up a compiled role by id (case-insensitive).</summary>
    bool TryGetRole(string? roleId, out CompiledRole? role);

    /// <summary>Resolves <paramref name="roleId"/>, falling back cleanly to the configured default role.</summary>
    CompiledRole ResolveRoleOrDefault(string? roleId);
}
