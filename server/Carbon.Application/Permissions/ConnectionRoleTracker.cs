// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.Permissions;
using Nalix.Abstractions.Networking;

namespace Carbon.Application.Permissions;

/// <summary>
/// Thread-safe tracker mapping authenticated connections to resolved <see cref="CompiledRole"/> snapshots and updating
/// live Nalix <see cref="IConnection.Level"/> values upon role change or <c>/reload</c> (ADR-065).
/// </summary>
public sealed class ConnectionRoleTracker : IConnectionRoleTracker
{
    private readonly ICommandAuthorization _authorization;
    private int _singleplayerAllowCheats;
    private readonly FrozenSet<string> _ownerUsernames;
    private readonly ConcurrentDictionary<ulong, TrackedSession> _sessions = new();

    /// <summary>Initializes a new instance of the <see cref="ConnectionRoleTracker"/> class.</summary>
    public ConnectionRoleTracker(
        ICommandAuthorization authorization,
        bool singleplayerAllowCheats = false,
        string? ownerAccountsCsv = null)
    {
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _singleplayerAllowCheats = singleplayerAllowCheats ? 1 : 0;
        _ownerUsernames = ParseOwnerAccounts(ownerAccountsCsv);
    }

    /// <inheritdoc/>
    public CompiledRole RegisterSession(
        ulong connectionId,
        Guid accountId,
        string username,
        string persistedRoleId,
        IConnection? connection = null)
    {
        string safeUser = username ?? string.Empty;
        string safeRole = string.IsNullOrWhiteSpace(persistedRoleId) ? _authorization.CurrentCatalog.DefaultRoleId : persistedRoleId.Trim();
        _sessions[connectionId] = new TrackedSession(accountId, safeUser, safeRole, connection);
        CompiledRole effective = this.ResolveEffectiveRole(safeUser, safeRole);
        connection?.Level = effective.TransportLevel;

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
        if (Volatile.Read(ref _singleplayerAllowCheats) != 0)
        {
            return catalog.ResolveRoleOrDefault(catalog.SingleplayerCheatsRoleId);
        }

        if (!string.IsNullOrWhiteSpace(username) && _ownerUsernames.Contains(username.Trim()))
        {
            if (catalog.TryGetRole("owner", out CompiledRole? ownerRole) && ownerRole is not null)
            {
                return ownerRole;
            }
        }

        return _authorization.ResolveRole(persistedRoleId);
    }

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

            session.PersistedRoleId = normalized;
            CompiledRole effective = this.ResolveEffectiveRole(session.Username, normalized);
            session.Connection?.Level = effective.TransportLevel;

            affectedConnections.Add(pair.Key);
            count++;
        }

        return count;
    }

    /// <inheritdoc/>
    public void CollectConnectionIds(List<ulong> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        foreach (ulong connectionId in _sessions.Keys)
        {
            destination.Add(connectionId);
        }
    }

    /// <inheritdoc/>
    public void CollectConnectionsForAccount(Guid accountId, List<ulong> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        foreach (KeyValuePair<ulong, TrackedSession> pair in _sessions)
        {
            if (pair.Value.AccountId == accountId)
            {
                destination.Add(pair.Key);
            }
        }
    }

    /// <inheritdoc/>
    public void RefreshAllConnectionLevels()
    {
        foreach (TrackedSession session in _sessions.Values)
        {
            if (session.Connection is null)
            {
                continue;
            }

            CompiledRole effective = this.ResolveEffectiveRole(session.Username, session.PersistedRoleId);
            session.Connection.Level = effective.TransportLevel;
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
            if (session.Connection is { } connection)
            {
                connection.Level = effective.TransportLevel;
            }

            affectedConnections.Add(pair.Key);
            count++;
        }

        return count;
    }

    private static FrozenSet<string> ParseOwnerAccounts(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
        {
            return FrozenSet<string>.Empty;
        }

        HashSet<string> set = new(StringComparer.OrdinalIgnoreCase);
        string[] parts = csv.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length > 0)
            {
                _ = set.Add(parts[i]);
            }
        }

        return set.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class TrackedSession(Guid accountId, string username, string persistedRoleId, IConnection? connection)
    {
        public Guid AccountId { get; } = accountId;
        public string Username { get; } = username;
        public string PersistedRoleId { get; set; } = persistedRoleId;
        public IConnection? Connection { get; } = connection;
    }
}
