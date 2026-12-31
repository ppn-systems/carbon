// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Nalix.Rbac.Roles;

namespace Carbon.Abstractions.Permissions;

/// <summary>
/// Tracks live authenticated connection roles and maps connections or accounts to effective <see cref="CompiledRole"/>
/// and <see cref="CommandCaller"/> instances (ADR-065, ADR-219).
/// </summary>
public interface IConnectionRoleTracker
{
    /// <summary>Gets the active compiled <see cref="RbacCatalog"/>.</summary>
    RbacCatalog CurrentCatalog { get; }

    /// <summary>Resolves a compiled role for an account role slug, falling back to the default role.</summary>
    CompiledRole ResolveRole(string? roleSlug);

    /// <summary>Atomically swaps the active <see cref="RbacCatalog"/> and refreshes all live connection levels.</summary>
    void UpdateCatalog(RbacCatalog catalog);

    /// <summary>Registers or updates the active session role for <paramref name="connectionId"/> upon sign-in.</summary>
    CompiledRole RegisterSession(
        ulong connectionId,
        Guid accountId,
        string username,
        string persistedRoleId);

    /// <summary>Removes <paramref name="connectionId"/> when the client signs out or disconnects.</summary>
    void ClearSession(ulong connectionId);

    /// <summary>Resolves the effective compiled role currently assigned to <paramref name="connectionId"/>.</summary>
    CompiledRole ResolveConnectionRole(ulong connectionId);

    /// <summary>Resolves the effective <see cref="CompiledRole"/> for an account username and persisted role id.</summary>
    CompiledRole ResolveEffectiveRole(string? username, string? persistedRoleId);

    /// <summary>Builds a <see cref="CommandCaller"/> for <paramref name="connectionId"/> if signed in.</summary>
    bool TryGetCaller(ulong connectionId, string characterName, out CommandCaller? caller);

    /// <summary>Updates the effective role of all live connections owned by <paramref name="accountId"/> and returns affected connection IDs.</summary>
    int UpdateRoleForAccount(Guid accountId, string newRoleId, List<ulong> affectedConnections);
}
