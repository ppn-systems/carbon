// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Friends;
using Carbon.Application.Data.Stores.Social;
using Carbon.Application.Social.State;

namespace Carbon.Application.Social.Friends;

/// <summary>
/// The friendship changes the store does not hold yet (ADR-060), and the only reader of the saved friend rows: a list
/// taken from the store counts together with every change made and not yet stored, those made while the read ran
/// included. A change is kept until <see cref="SocialSaveQueue"/> wrote it or gave it up. Thread-safe.
/// </summary>
/// <param name="store">Saved friendships, or <see langword="null"/> when nothing is saved.</param>
/// <param name="saves">Orders and retries the writes.</param>
internal sealed class FriendshipLedger(FriendStore? store, SocialSaveQueue saves)
{
    private readonly FriendStore? _store = store;
    private readonly Lock _gate = new();
    private readonly List<Change> _unstored = [];
    private readonly List<Read> _reads = [];

    /// <summary>Saves a friendship on both sides.</summary>
    public void Add(FriendRecord a, FriendRecord b) =>
        this.Record(new Change(a.FriendId, b.FriendId, a, b), to => to.Friends.AddFriendshipAsync(a, b));

    /// <summary>Deletes a friendship on both sides.</summary>
    public void Remove(Guid first, Guid second) =>
        this.Record(new Change(first, second, null, null), to => to.Friends.RemoveFriendshipAsync(first, second));

    /// <summary>Starts a read of a character's friends; every change from now until it is disposed counts.</summary>
    public Read Begin(Guid characterId)
    {
        Read read = new(this, characterId);
        lock (_gate)
        {
            foreach (Change change in _unstored)
            {
                read.Note(change);
            }

            _reads.Add(read);
        }

        return read;
    }

    private void Record(Change change, Func<SocialStores, Task> save)
    {
        if (_store is not null)
        {
            lock (_gate)
            {
                _unstored.Add(change);
                foreach (Read read in _reads)
                {
                    read.Note(change);
                }
            }
        }

        saves.Enqueue(save, change.First, change.Second, () => this.Settle(change));
    }

    private void Settle(Change change)
    {
        lock (_gate)
        {
            _ = _unstored.Remove(change);
        }
    }

    /// <summary>One read of a character's friend rows.</summary>
    /// <param name="ledger">Whose changes count over the rows.</param>
    /// <param name="characterId">Whose list is read.</param>
    internal sealed class Read(FriendshipLedger ledger, Guid characterId) : IDisposable
    {
        private readonly List<Change> _changes = [];

        /// <summary>Reads the saved rows.</summary>
        public Task<IReadOnlyList<FriendRecord>> LoadAsync() =>
            ledger._store?.LoadFriendsAsync(characterId) ?? Task.FromResult<IReadOnlyList<FriendRecord>>([]);

        /// <summary>
        /// Gets the list: the rows with the changes on top. Call it where no further change can be made before the list
        /// is in use.
        /// </summary>
        public Dictionary<Guid, FriendRecord> Merge(IReadOnlyList<FriendRecord> rows)
        {
            Dictionary<Guid, FriendRecord> friends = new(rows.Count);
            for (int i = 0; i < rows.Count; i++)
            {
                friends[rows[i].FriendId] = rows[i];
            }

            lock (ledger._gate)
            {
                foreach (Change change in _changes)
                {
                    change.ApplyTo(characterId, friends);
                }
            }

            return friends;
        }

        public void Note(Change change)
        {
            if (change.First == characterId || change.Second == characterId)
            {
                _changes.Add(change);
            }
        }

        public void Dispose()
        {
            lock (ledger._gate)
            {
                _ = ledger._reads.Remove(this);
            }
        }
    }

    /// <summary>A friendship added (both records) or removed (neither) between two characters.</summary>
    internal sealed class Change(Guid first, Guid second, FriendRecord? firstRecord, FriendRecord? secondRecord)
    {
        public Guid First { get; } = first;

        public Guid Second { get; } = second;

        public void ApplyTo(Guid owner, Dictionary<Guid, FriendRecord> friends)
        {
            (Guid friendId, FriendRecord? friend) = owner == this.First ? (this.Second, secondRecord) : (this.First, firstRecord);
            if (friend is null)
            {
                _ = friends.Remove(friendId);
            }
            else
            {
                // A row the store holds already is the fresher one.
                _ = friends.TryAdd(friendId, friend);
            }
        }
    }
}
