// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;

namespace Carbon.Application.Permissions;

/// <summary>
/// Thread-safe tracker mapping authenticated connections to resolved <see cref="CompiledRole"/> snapshots and pushing
/// privilege level updates through <see cref="IConnectionPrivilegeSink"/> upon role changes or <c>/reload</c> (ADR-065).
/// </summary>
public sealed class ConnectionRoleTracker : IConnectionRoleTracker, ISingleplayerCheatsOverride
{
    private readonly ICommandAuthorization _authorization;
    private readonly IWorldDoor? _door;
    private readonly IConnectionPrivilegeSink? _privilegeSink;
    private int _singleplayerAllowCheats;
    private readonly FrozenSet<string> _ownerUsernames;
    private readonly ConcurrentDictionary<ulong, TrackedSession> _sessions = new();

    /// <summary>Initializes a new instance of the <see cref="ConnectionRoleTracker"/> class.</summary>
    public ConnectionRoleTracker(
        ICommandAuthorization authorization,
        bool singleplayerAllowCheats = false,
        string? ownerAccountsCsv = null,
        IConnectionPrivilegeSink? privilegeSink = null,
        IWorldDoor? door = null)
    {
        _door = door;
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _singleplayerAllowCheats = singleplayerAllowCheats ? 1 : 0;
        _ownerUsernames = OwnerAccountList.Parse(ownerAccountsCsv).ToFrozenSet(StringComparer.OrdinalIgnoreCase);
        _privilegeSink = privilegeSink;
    }

    /// <inheritdoc/>
    public bool IsSingleplayerAllowCheatsEnabled => Volatile.Read(ref _singleplayerAllowCheats) != 0;

    /// <inheritdoc/>
    public CompiledRole RegisterSession(
        ulong connectionId,
        Guid accountId,
        string username,
        string persistedRoleId)
    {
        string safeUser = username ?? string.Empty;
        string safeRole = string.IsNullOrWhiteSpace(persistedRoleId) ? _authorization.CurrentCatalog.DefaultRoleId : persistedRoleId.Trim();
        _sessions[connectionId] = new TrackedSession(accountId, safeUser, safeRole);
        CompiledRole effective = this.ResolveEffectiveRole(safeUser, safeRole);
        _privilegeSink?.ApplyRolePrivilege(connectionId, effective);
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
            return _authorization.ResolveRole(null);
        }

        return this.ResolveEffectiveRole(session.Username, session.PersistedRoleId);
    }

    /// <inheritdoc/>
    public CompiledRole ResolveEffectiveRole(string? username, string? persistedRoleId)
    {
        IRoleCatalog catalog = _authorization.CurrentCatalog;
        if (_door is { IsLocalWorld: true })
        {
            // Nobody but the owner has rights in a local world, whatever is stored or listed (ADR-203 D4).
            if (!_door.IsOwnerName(username))
            {
                return catalog.ResolveRoleOrDefault(catalog.DefaultRoleId);
            }

            return Volatile.Read(ref _singleplayerAllowCheats) != 0
                ? catalog.ResolveRoleOrDefault(catalog.SingleplayerCheatsRoleId)
                : _authorization.ResolveRole(persistedRoleId);
        }

        if (!string.IsNullOrWhiteSpace(username) && _ownerUsernames.Contains(username.Trim()))
        {
            if (catalog.TryGetRole(catalog.OwnerRoleId, out CompiledRole? ownerRole) && ownerRole is not null)
            {
                return ownerRole;
            }
        }

        return _authorization.ResolveRole(persistedRoleId);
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
        string normalized = string.IsNullOrWhiteSpace(newRoleId) ? _authorization.CurrentCatalog.DefaultRoleId : newRoleId.Trim();
        foreach (KeyValuePair<ulong, TrackedSession> pair in _sessions)
        {
            TrackedSession session = pair.Value;
            if (session.AccountId != accountId)
            {
                continue;
            }

            CompiledRole effective = this.ResolveEffectiveRole(session.Username, normalized);
            _sessions[pair.Key] = session with { PersistedRoleId = normalized };
            _privilegeSink?.ApplyRolePrivilege(pair.Key, effective);

            affectedConnections.Add(pair.Key);
            count++;
        }

        return count;
    }

    /// <inheritdoc/>
    public void RefreshAllConnectionLevels()
    {
        if (_privilegeSink is null)
        {
            return;
        }

        foreach (KeyValuePair<ulong, TrackedSession> pair in _sessions)
        {
            TrackedSession session = pair.Value;
            CompiledRole effective = this.ResolveEffectiveRole(session.Username, session.PersistedRoleId);
            _privilegeSink.ApplyRolePrivilege(pair.Key, effective);
        }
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
            _privilegeSink?.ApplyRolePrivilege(pair.Key, effective);

            affectedConnections.Add(pair.Key);
            count++;
        }

        return count;
    }

    private sealed record TrackedSession(Guid AccountId, string Username, string PersistedRoleId);
}
