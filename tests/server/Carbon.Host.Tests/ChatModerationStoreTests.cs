// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Infrastructure.Persistence.Sqlite;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Chat block lists and mutes survive a restart (<c>0028_chat_moderation</c>, ADR-058).</summary>
public sealed class ChatModerationStoreTests
{
    [Fact]
    public async Task SqliteStore_SavesAndReloadsBlocksAndMute_AndReplacesTheRow()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-chat-moderation-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            SqliteSchemaMigrator migrator = new(factory);
            await migrator.MigrateAsync().ConfigureAwait(true);
            await migrator.MigrateAsync().ConfigureAwait(true);
            SqliteChatModerationStore store = new(factory);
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
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }
}
