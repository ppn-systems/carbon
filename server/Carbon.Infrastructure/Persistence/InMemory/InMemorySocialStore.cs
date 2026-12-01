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
    private readonly Dictionary<Guid, Dictionary<Guid, string>> _friends = [];
    private readonly Dictionary<Guid, GuildRecord> _guilds = [];
    private readonly Lock _gate = new();

    /// <inheritdoc/>
    public Task<IReadOnlyList<FriendRecord>> LoadFriendsAsync(Guid characterId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            List<FriendRecord> list = [];
            if (_friends.TryGetValue(characterId, out Dictionary<Guid, string>? row))
            {
                foreach (KeyValuePair<Guid, string> kvp in row)
                {
                    list.Add(new FriendRecord(kvp.Key, kvp.Value));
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
            this.Row(a.FriendId)[b.FriendId] = b.FriendName;
            this.Row(b.FriendId)[a.FriendId] = a.FriendName;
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
        }

        return Task.CompletedTask;
    }

    private Dictionary<Guid, string> Row(Guid id)
    {
        if (!_friends.TryGetValue(id, out Dictionary<Guid, string>? row))
        {
            row = [];
            _friends[id] = row;
        }

        return row;
    }
}
