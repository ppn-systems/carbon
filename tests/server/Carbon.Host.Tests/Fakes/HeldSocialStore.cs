// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Application.Social;

namespace Carbon.Host.Tests.Fakes;

/// <summary>A real in-memory <see cref="CarbonDatabase"/> whose friendship writes and friend reads can be made to wait, and to fail.</summary>
internal sealed class HeldSocialStore : IDisposable
{
    private readonly CarbonDatabase _db;
    private TaskCompletionSource? _writes;
    private TaskCompletionSource? _read;

    public HeldSocialStore()
    {
        _db = CarbonDatabase.CreateInMemory();
        _db.BeforeReadHook = () =>
        {
            if (this.FailReads)
            {
                throw new IOException("the store is down");
            }
        };
        _db.AsyncReadGate = async ct =>
        {
            if (_read is { } held)
            {
                _read = null;
                await held.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };
        _db.BeforeWriteHook = (table, _) =>
        {
            if (this.FailWrites && string.Equals(table, "friends", StringComparison.Ordinal))
            {
                throw new IOException("the store is down");
            }
        };
        _db.AsyncWriteGate = async (table, _, ct) =>
        {
            if (string.Equals(table, "friends", StringComparison.Ordinal) && _writes is { } held)
            {
                await held.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };
    }

    public bool FailWrites { get; set; }

    public bool FailReads { get; set; }

    public SocialStores Stores => _db.Social;

    public FriendStore Friends => _db.Friends;

    public GuildStore Guilds => _db.Guilds;

    public GuildApplicationStore Applications => _db.GuildApplications;

    public void HoldWrites() => _writes = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public void ReleaseWrites()
    {
        TaskCompletionSource? held = _writes;
        _writes = null;
        held?.SetResult();
    }

    /// <summary>Holds the next friend read until the returned source is completed.</summary>
    public TaskCompletionSource HoldNextRead() => _read = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>What the store holds, past every failure and hold.</summary>
    public Task<IReadOnlyList<FriendRecord>> RowsAsync(Guid characterId) =>
        Task.FromResult(_db.ReadDirect<Guid, IReadOnlyList<FriendRecord>>(characterId, static (snap, id) =>
        {
            List<FriendRecord> list = [];
            foreach (Application.Data.Tables.Social.Friend row in snap.QueryIndex<ulong, Application.Data.Tables.Social.Friend, Guid>(Application.Data.Tables.Social.Friend.IndexByCharacterId, id))
            {
                list.Add(new FriendRecord(row.FriendId, row.FriendName, 0UL, 0, 0L));
            }

            return list;
        }));

    public Task<IReadOnlyList<FriendRecord>> LoadFriendsAsync(Guid characterId, CancellationToken ct = default) =>
        _db.Friends.LoadFriendsAsync(characterId, ct);

    public Task AddFriendshipAsync(FriendRecord a, FriendRecord b, CancellationToken ct = default) =>
        _db.Friends.AddFriendshipAsync(a, b, ct);

    public Task RemoveFriendshipAsync(Guid a, Guid b, CancellationToken ct = default) =>
        _db.Friends.RemoveFriendshipAsync(a, b, ct);

    public Task<IReadOnlyList<GuildRecord>> LoadGuildsAsync(CancellationToken ct = default) =>
        _db.Guilds.LoadGuildsAsync(ct);

    public Task SaveGuildAsync(GuildRecord guild, CancellationToken ct = default) =>
        _db.Guilds.SaveGuildAsync(guild, ct);

    public Task DeleteGuildAsync(Guid guildId, CancellationToken ct = default) =>
        _db.Guilds.DeleteGuildAsync(guildId, ct);

    public Task<IReadOnlyList<GuildApplicationRecord>> LoadGuildApplicationsAsync(CancellationToken ct = default) =>
        _db.GuildApplications.LoadGuildApplicationsAsync(ct);

    public Task UpsertGuildApplicationAsync(GuildApplicationRecord application, CancellationToken ct = default) =>
        _db.GuildApplications.UpsertGuildApplicationAsync(application, ct);

    public Task DeleteGuildApplicationAsync(Guid guildId, Guid characterId, CancellationToken ct = default) =>
        _db.GuildApplications.DeleteGuildApplicationAsync(guildId, characterId, ct);

    public Task DeleteGuildApplicationsForCharacterAsync(Guid characterId, CancellationToken ct = default) =>
        _db.GuildApplications.DeleteGuildApplicationsForCharacterAsync(characterId, ct);

    public void Dispose() => _db.Dispose();
}
