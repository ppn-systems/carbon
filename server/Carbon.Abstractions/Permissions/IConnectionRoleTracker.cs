// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Nalix.Abstractions.Networking;

namespace Carbon.Abstractions.Permissions;

/// <summary>
/// Tracks live authenticated connection roles and maps connections or accounts to effective <see cref="CompiledRole"/>
/// and <see cref="CommandCaller"/> instances (ADR-065).
/// </summary>
public interface IConnectionRoleTracker
{
    /// <summary>Registers or updates the active session role for <paramref name="connectionId"/> upon sign-in.</summary>
    CompiledRole RegisterSession(
        ulong connectionId,
        Guid accountId,
        string username,
        string persistedRoleId,
        IConnection? connection = null);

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

    /// <summary>Collects all currently tracked authenticated connection IDs into <paramref name="destination"/>.</summary>
    void CollectConnectionIds(List<ulong> destination);

    /// <summary>Collects all currently tracked connection IDs owned by <paramref name="accountId"/>.</summary>
    void CollectConnectionsForAccount(Guid accountId, List<ulong> destination);

    /// <summary>Refreshes Nalix transport permission levels for every active tracked connection (e.g. after <c>/reload</c>).</summary>
    void RefreshAllConnectionLevels();

    /// <summary>Updates the live singleplayer Allow Cheats override and returns affected active connection IDs.</summary>
    int SetSingleplayerAllowCheats(bool allowCheats, List<ulong> affectedConnections);
}
