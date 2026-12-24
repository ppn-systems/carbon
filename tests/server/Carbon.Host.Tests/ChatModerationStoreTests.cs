// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Infrastructure.Persistence;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Chat;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Chat block lists and mutes survive a restart (<c>0028_chat_moderation</c>, ADR-058).</summary>
public sealed class ChatModerationStoreTests
{
    [Theory]
    [OnEachProvider]
    public async Task Store_SavesAndReloadsBlocksAndMute_AndReplacesTheRow(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = database.Open();
        await stores.Migrator.MigrateAsync().ConfigureAwait(true);
        await stores.Migrator.MigrateAsync().ConfigureAwait(true);
        IChatModerationStore store = stores.ChatModeration;
        Guid characterId = Guid.NewGuid();
        DateTimeOffset mutedUntil = DateTimeOffset.FromUnixTimeMilliseconds(1_900_000_000_000);

        (await store.LoadAsync(characterId).ConfigureAwait(true)).Should().BeNull();

        await store.SaveAsync(new ChatModerationRecord(characterId, ["Ann", "Cid"], mutedUntil, 2)).ConfigureAwait(true);
        ChatModerationRecord? loaded = await store.LoadAsync(characterId).ConfigureAwait(true);
        loaded!.BlockedNames.Should().Equal("Ann", "Cid");
        loaded.MutedUntilUtc.Should().Be(mutedUntil);
        loaded.MuteLevel.Should().Be(2);

        await store.SaveAsync(new ChatModerationRecord(characterId, [], DateTimeOffset.MinValue, 0)).ConfigureAwait(true);
        ChatModerationRecord? cleared = await store.LoadAsync(characterId).ConfigureAwait(true);
        cleared!.BlockedNames.Should().BeEmpty();
        cleared.MutedUntilUtc.Should().Be(DateTimeOffset.MinValue);
        cleared.MuteLevel.Should().Be(0);
    }
}
