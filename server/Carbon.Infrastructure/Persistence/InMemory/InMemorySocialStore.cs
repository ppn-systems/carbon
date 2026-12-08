// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;

namespace Carbon.Infrastructure.Persistence.InMemory;

/// <summary>In-memory <see cref="ISocialStore"/> (tests and stores without a database).</summary>
public sealed class InMemorySocialStore : ISocialStore
{
    private readonly Dictionary<Guid, Dictionary<Guid, FriendRecord>> _friends = [];
    private readonly Dictionary<Guid, GuildRecord> _guilds = [];
    private readonly Dictionary<(Guid GuildId, Guid CharacterId), GuildApplicationRecord> _applications = [];
    private readonly Lock _gate = new();

    /// <inheritdoc/>
    public Task<IReadOnlyList<FriendRecord>> LoadFriendsAsync(Guid characterId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            List<FriendRecord> list = [];
            if (_friends.TryGetValue(characterId, out Dictionary<Guid, FriendRecord>? row))
            {
                foreach (FriendRecord friend in row.Values)
                {
                    list.Add(friend);
                }
            }

            return Task.FromResult<IReadOnlyList<FriendRecord>>(list);
        }
    }

    /// <inheritdoc/>
    public Task AddFriendshipAsync(FriendRecord a, FriendRecord b, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        lock (_gate)
        {
            this.Row(a.FriendId)[b.FriendId] = b;
            this.Row(b.FriendId)[a.FriendId] = a;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task RemoveFriendshipAsync(Guid a, Guid b, CancellationToken ct = default)
    {
        lock (_gate)
        {
            _ = this.Row(a).Remove(b);
            _ = this.Row(b).Remove(a);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<GuildRecord>> LoadGuildsAsync(CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<GuildRecord>>([.. _guilds.Values]);
        }
    }

    /// <inheritdoc/>
    public Task SaveGuildAsync(GuildRecord guild, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(guild);
        lock (_gate)
        {
            _guilds[guild.GuildId] = guild with { Members = [.. guild.Members] };
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteGuildAsync(Guid guildId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            _ = _guilds.Remove(guildId);
            this.RemoveAppsWhere(key => key.GuildId == guildId);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<GuildApplicationRecord>> LoadGuildApplicationsAsync(CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<GuildApplicationRecord>>([.. _applications.Values]);
        }
    }

    /// <inheritdoc/>
    public Task UpsertGuildApplicationAsync(GuildApplicationRecord application, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(application);
        lock (_gate)
        {
            _applications[(application.GuildId, application.CharacterId)] = application;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteGuildApplicationAsync(Guid guildId, Guid characterId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            _ = _applications.Remove((guildId, characterId));
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteGuildApplicationsForCharacterAsync(Guid characterId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            this.RemoveAppsWhere(key => key.CharacterId == characterId);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteGuildApplicationsForGuildAsync(Guid guildId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            this.RemoveAppsWhere(key => key.GuildId == guildId);
        }

        return Task.CompletedTask;
    }

    private void RemoveAppsWhere(Func<(Guid GuildId, Guid CharacterId), bool> predicate)
    {
        List<(Guid, Guid)> toRemove = [];
        foreach ((Guid, Guid) key in _applications.Keys)
        {
            if (predicate(key))
            {
                toRemove.Add(key);
            }
        }

        for (int i = 0; i < toRemove.Count; i++)
        {
            _ = _applications.Remove(toRemove[i]);
        }
    }

    private Dictionary<Guid, FriendRecord> Row(Guid id)
    {
        if (!_friends.TryGetValue(id, out Dictionary<Guid, FriendRecord>? row))
        {
            row = [];
            _friends[id] = row;
        }

        return row;
    }
}
