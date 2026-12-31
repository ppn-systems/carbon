// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;
using Nalix.Abstractions.Security;
using Nalix.Rbac.Roles;

namespace Carbon.Application.Permissions;

/// <summary>
/// Thread-safe tracker mapping authenticated connections to resolved <see cref="CompiledRole"/> snapshots and pushing
/// privilege level updates upon role changes or <c>/reload</c> (ADR-065, ADR-219).
/// </summary>
public sealed class ConnectionRoleTracker : IConnectionRoleTracker, ISingleplayerCheatsOverride
{
    private RbacCatalog _catalog;
    private readonly IWorldDoor? _door;
    private readonly Action<ulong, PermissionLevel>? _onLevelChanged;
    private int _singleplayerAllowCheats;
    private readonly FrozenSet<string> _ownerUsernames;
    private readonly ConcurrentDictionary<ulong, TrackedSession> _sessions = new();

    /// <summary>Initializes a new instance of the <see cref="ConnectionRoleTracker"/> class.</summary>
    public ConnectionRoleTracker(
        RbacCatalog catalog,
        bool singleplayerAllowCheats = false,
        string? ownerAccountsCsv = null,
        Action<ulong, PermissionLevel>? onLevelChanged = null,
        IWorldDoor? door = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _door = door;
        _singleplayerAllowCheats = singleplayerAllowCheats ? 1 : 0;
        _ownerUsernames = OwnerAccountList.Parse(ownerAccountsCsv).ToFrozenSet(StringComparer.OrdinalIgnoreCase);
        _onLevelChanged = onLevelChanged;
    }

    /// <inheritdoc/>
    public RbacCatalog CurrentCatalog => Volatile.Read(ref _catalog);

    /// <inheritdoc/>
    public bool IsSingleplayerAllowCheatsEnabled => Volatile.Read(ref _singleplayerAllowCheats) != 0;

    /// <inheritdoc/>
    public CompiledRole ResolveRole(string? roleSlug) =>
        this.CurrentCatalog.ResolveOrDefault(roleSlug);

    /// <inheritdoc/>
    public void UpdateCatalog(RbacCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _ = Interlocked.Exchange(ref _catalog, catalog);
        this.RefreshAllConnectionLevels();
    }

    /// <inheritdoc/>
    public CompiledRole RegisterSession(
        ulong connectionId,
        Guid accountId,
        string username,
        string persistedRoleId)
    {
        string safeUser = username ?? string.Empty;
        string safeRole = string.IsNullOrWhiteSpace(persistedRoleId) ? this.CurrentCatalog.DefaultRoleSlug() : persistedRoleId.Trim();
        _sessions[connectionId] = new TrackedSession(accountId, safeUser, safeRole);
        CompiledRole effective = this.ResolveEffectiveRole(safeUser, safeRole);
        _onLevelChanged?.Invoke(connectionId, effective.Level);
        return effective;
    }

    /// <inheritdoc/>
    public void ClearSession(ulong connectionId) =>
        _ = _sessions.TryRemove(connectionId, out _);

    /// <inheritdoc/>
    public CompiledRole ResolveConnectionRole(ulong connectionId)
    {
        if (!_sessions.TryGetValue(connectionId, out TrackedSession? session))
        {
            return this.CurrentCatalog.ResolveOrDefault(null);
        }

        return this.ResolveEffectiveRole(session.Username, session.PersistedRoleId);
    }

    /// <inheritdoc/>
    public CompiledRole ResolveEffectiveRole(string? username, string? persistedRoleId)
    {
        RbacCatalog catalog = this.CurrentCatalog;
        if (_door is { IsLocalWorld: true })
        {
            // Nobody but the owner has rights in a local world, whatever is stored or listed (ADR-203 D4).
            if (!_door.IsOwnerName(username))
            {
                return catalog.ResolveOrDefault(catalog.DefaultRoleSlug());
            }

            return Volatile.Read(ref _singleplayerAllowCheats) != 0
                ? catalog.ResolveOrDefault(CarbonRoles.Owner)
                : catalog.ResolveOrDefault(persistedRoleId);
        }

        if (!string.IsNullOrWhiteSpace(username) && _ownerUsernames.Contains(username.Trim()))
        {
            if (catalog.TryGetRole(CarbonRoles.Owner, out CompiledRole? ownerRole) && ownerRole is not null)
            {
                return ownerRole;
            }
        }

        return catalog.ResolveOrDefault(persistedRoleId);
    }

    /// <inheritdoc/>
    public bool IsOwner(ulong connectionId) =>
        _sessions.TryGetValue(connectionId, out TrackedSession? session) && _door?.IsOwnerName(session.Username) == true;

    /// <inheritdoc/>
    public bool TryGetCaller(ulong connectionId, string characterName, out CommandCaller? caller)
    {
        if (!_sessions.TryGetValue(connectionId, out TrackedSession? session))
        {
            caller = null;
            return false;
        }

        CompiledRole effective = this.ResolveEffectiveRole(session.Username, session.PersistedRoleId);
        string resolvedName = string.IsNullOrWhiteSpace(characterName) ? session.Username : characterName;
        caller = new CommandCaller(connectionId, session.AccountId, resolvedName, effective);
        return true;
    }

    /// <inheritdoc/>
    public int UpdateRoleForAccount(Guid accountId, string newRoleId, List<ulong> affectedConnections)
    {
        ArgumentNullException.ThrowIfNull(affectedConnections);
        int count = 0;
        string normalized = string.IsNullOrWhiteSpace(newRoleId) ? this.CurrentCatalog.DefaultRoleSlug() : newRoleId.Trim();
        foreach (KeyValuePair<ulong, TrackedSession> pair in _sessions)
        {
            TrackedSession session = pair.Value;
            if (session.AccountId != accountId)
            {
                continue;
            }

            CompiledRole effective = this.ResolveEffectiveRole(session.Username, normalized);
            _sessions[pair.Key] = session with { PersistedRoleId = normalized };
            _onLevelChanged?.Invoke(pair.Key, effective.Level);

            affectedConnections.Add(pair.Key);
            count++;
        }

        return count;
    }

    /// <inheritdoc/>
    public int SetSingleplayerAllowCheats(bool allowCheats, List<ulong> affectedConnections)
    {
        ArgumentNullException.ThrowIfNull(affectedConnections);
        Volatile.Write(ref _singleplayerAllowCheats, allowCheats ? 1 : 0);

        int count = 0;
        foreach (KeyValuePair<ulong, TrackedSession> pair in _sessions)
        {
            TrackedSession session = pair.Value;
            CompiledRole effective = this.ResolveEffectiveRole(session.Username, session.PersistedRoleId);
            _onLevelChanged?.Invoke(pair.Key, effective.Level);

            affectedConnections.Add(pair.Key);
            count++;
        }

        return count;
    }

    private void RefreshAllConnectionLevels()
    {
        if (_onLevelChanged is null)
        {
            return;
        }

        foreach (KeyValuePair<ulong, TrackedSession> pair in _sessions)
        {
            TrackedSession session = pair.Value;
            CompiledRole effective = this.ResolveEffectiveRole(session.Username, session.PersistedRoleId);
            _onLevelChanged.Invoke(pair.Key, effective.Level);
        }
    }

    private sealed record TrackedSession(Guid AccountId, string Username, string PersistedRoleId);
}
