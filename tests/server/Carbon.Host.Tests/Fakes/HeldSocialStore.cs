// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;

namespace Carbon.Host.Tests.Fakes;

/// <summary>A social store whose friendship writes and friend reads can be made to wait, and to fail.</summary>
internal sealed class HeldSocialStore : ISocialStore
{
    private readonly InMemorySocialStore _inner = new();
    private TaskCompletionSource? _writes;
    private TaskCompletionSource? _read;

    public bool FailWrites { get; set; }

    public bool FailReads { get; set; }

    /// <summary>Gets how many friend lists were asked for.</summary>
    public int Reads { get; private set; }

    public void HoldWrites() => _writes = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public void ReleaseWrites()
    {
        TaskCompletionSource? held = _writes;
        _writes = null;
        held?.SetResult();
    }

    /// <summary>Holds the next friend read after it took its rows, until the returned source is completed.</summary>
    public TaskCompletionSource HoldNextRead() => _read = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>What the store holds, past every failure and hold.</summary>
    public Task<IReadOnlyList<FriendRecord>> RowsAsync(Guid characterId) => _inner.LoadFriendsAsync(characterId);

    public async Task<IReadOnlyList<FriendRecord>> LoadFriendsAsync(Guid characterId, CancellationToken ct = default)
    {
        this.Reads++;
        if (this.FailReads)
        {
            throw new IOException("the store is down");
        }

        IReadOnlyList<FriendRecord> rows = await _inner.LoadFriendsAsync(characterId, ct).ConfigureAwait(false);
        if (_read is { } held)
        {
            _read = null;
            await held.Task.ConfigureAwait(false);
        }

        return rows;
    }

    public async Task AddFriendshipAsync(FriendRecord a, FriendRecord b, CancellationToken ct = default)
    {
        await this.WriteAsync().ConfigureAwait(false);
        await _inner.AddFriendshipAsync(a, b, ct).ConfigureAwait(false);
    }

    public async Task RemoveFriendshipAsync(Guid a, Guid b, CancellationToken ct = default)
    {
        await this.WriteAsync().ConfigureAwait(false);
        await _inner.RemoveFriendshipAsync(a, b, ct).ConfigureAwait(false);
    }

    public Task<IReadOnlyList<GuildRecord>> LoadGuildsAsync(CancellationToken ct = default) => _inner.LoadGuildsAsync(ct);

    public Task SaveGuildAsync(GuildRecord guild, CancellationToken ct = default) => _inner.SaveGuildAsync(guild, ct);

    public Task DeleteGuildAsync(Guid guildId, CancellationToken ct = default) => _inner.DeleteGuildAsync(guildId, ct);

    public Task<IReadOnlyList<GuildApplicationRecord>> LoadGuildApplicationsAsync(CancellationToken ct = default) =>
        _inner.LoadGuildApplicationsAsync(ct);

    public Task UpsertGuildApplicationAsync(GuildApplicationRecord application, CancellationToken ct = default) =>
        _inner.UpsertGuildApplicationAsync(application, ct);

    public Task DeleteGuildApplicationAsync(Guid guildId, Guid characterId, CancellationToken ct = default) =>
        _inner.DeleteGuildApplicationAsync(guildId, characterId, ct);

    public Task DeleteGuildApplicationsForCharacterAsync(Guid characterId, CancellationToken ct = default) =>
        _inner.DeleteGuildApplicationsForCharacterAsync(characterId, ct);

    private async Task WriteAsync()
    {
        if (_writes is { } held)
        {
            await held.Task.ConfigureAwait(false);
        }

        if (this.FailWrites)
        {
            throw new IOException("the store is down");
        }
    }
}
