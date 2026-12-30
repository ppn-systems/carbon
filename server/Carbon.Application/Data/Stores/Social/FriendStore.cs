// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Application.Data.Tables.Identity;
using Carbon.Application.Data.Tables.Social;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.Social;

/// <summary>Friend lists over <c>Nalix.Database</c> (table <c>friends</c>, ADR-060).</summary>
public sealed class FriendStore
{
    private readonly CarbonDatabase _database;

    internal FriendStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads all friends of <paramref name="characterId"/> joined with current character standing.</summary>
    public Task<IReadOnlyList<FriendRecord>> LoadFriendsAsync(Guid characterId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return _database.ReadAsync<Guid, IReadOnlyList<FriendRecord>>(characterId, static (snap, id) =>
        {
            List<FriendRecord> list = [];
            foreach (Friend row in snap.QueryIndex<ulong, Friend, Guid>(Friend.IndexByCharacterId, id))
            {
                (ulong power, byte classId, long lastOnlineSec) = snap.TryFindByKey<Guid, Character>(row.FriendId, out Character ch)
                    ? (ch.Power, ch.ClassId, ch.LastOnlineMs / 1000L)
                    : (0UL, (byte)0, 0L);
                list.Add(new FriendRecord(row.FriendId, row.FriendName, power, classId, lastOnlineSec));
            }

            return list;
        }, ct);
    }

    internal Action<FriendRecord, FriendRecord>? OnAddFriendship { get; set; }

    internal Action<Guid, Guid>? OnRemoveFriendship { get; set; }

    /// <summary>Upserts a mutual friendship between <paramref name="a"/> and <paramref name="b"/> in one transaction.</summary>
    public Task AddFriendshipAsync(FriendRecord a, FriendRecord b, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        this.OnAddFriendship?.Invoke(a, b);
        return _database.WriteAsync("friends", "UPSERT", (a, b), static (tx, pair) =>
        {
            TableSet<ulong, Friend> table = tx.Table<ulong, Friend>();
            UpsertSide(table, pair.a.FriendId, pair.b.FriendId, pair.b.FriendName);
            UpsertSide(table, pair.b.FriendId, pair.a.FriendId, pair.a.FriendName);
        }, ct);
    }

    /// <summary>Removes both directions of a friendship between <paramref name="a"/> and <paramref name="b"/>.</summary>
    public Task RemoveFriendshipAsync(Guid a, Guid b, CancellationToken ct = default)
    {
        this.OnRemoveFriendship?.Invoke(a, b);
        return _database.WriteAsync("friends", "DELETE", (a, b), static (tx, pair) =>
        {
            TableSet<ulong, Friend> table = tx.Table<ulong, Friend>();
            DeleteSide(table, pair.a, pair.b);
            DeleteSide(table, pair.b, pair.a);
        }, ct);
    }

    private static void UpsertSide(TableSet<ulong, Friend> table, Guid characterId, Guid friendId, string friendName)
    {
        if (table.TryFindByUniqueIndex(Friend.IndexByCharacterIdAndFriendId, (characterId, friendId), out Friend existing))
        {
            existing.FriendName = friendName;
            _ = table.Update(in existing);
        }
        else
        {
            _ = table.Insert(new Friend
            {
                CharacterId = characterId,
                FriendId = friendId,
                FriendName = friendName,
            });
        }
    }

    private static void DeleteSide(TableSet<ulong, Friend> table, Guid characterId, Guid friendId)
    {
        if (table.TryFindByUniqueIndex(Friend.IndexByCharacterIdAndFriendId, (characterId, friendId), out Friend existing))
        {
            _ = table.Delete(existing.Id);
        }
    }
}
