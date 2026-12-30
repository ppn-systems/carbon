// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Social.Guilds;
using Carbon.Items.Containers;
using Carbon.Social.Guilds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// End-to-end persistence tests for <see cref="CarbonDatabase"/> over <c>Nalix.Database</c> (ADR-217):
/// WAL replay across reopen, online LZ4 <see cref="DatabaseBackup"/> snapshots and pruning,
/// <see cref="DatabaseGuard"/> refusal on foreign directories, and atomic multi-table rollback.
/// </summary>
public sealed class NalixDatabasePersistenceTests
{
    [Fact]
    public async Task WalReplay_AcrossReopen_RoundTripsAccountsCharactersChunksMailAuctionAndGuilds()
    {
        using TestDatabase database = TestDatabase.Create();
        Guid accountId = Guid.NewGuid();
        Guid characterId = Guid.NewGuid();
        Guid recipientId = Guid.NewGuid();
        Guid guildId = Guid.NewGuid();
        DateTimeOffset now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
        long nowMs = now.ToUnixTimeMilliseconds();
        ItemSlot sword = new(101U, 1, 77UL, 9.5f);

        CarbonDatabase stores = database.Database;
        (await stores.Accounts.TryCreateAsync(new AccountRecord(
            accountId, "hero", "HERO", new PasswordVerifier("v1"), now, IsBanned: false)).ConfigureAwait(true)).Should().BeTrue();

        CharacterRecord character = new(
            characterId, accountId, "Alda", 123UL, default, 10f, 20f, 100f, 100f, 0, [1, 2, 3], now, Gold: 500L);
        CharacterRecord recipient = new(
            recipientId, accountId, "Bob", 0UL, default, 0f, 0f, 100f, 100f, 0, [], now, Gold: 50L);
        (await stores.Characters.TryCreateAsync(character).ConfigureAwait(true)).Should().BeTrue();
        (await stores.Characters.TryCreateAsync(recipient).ConfigureAwait(true)).Should().BeTrue();

        await stores.ChunkDeltas.SaveBatchAsync([new ChunkDeltaRecord(3, -4, 7U, 1, [9, 8, 7], "overworld")]).ConfigureAwait(true);

        MailRecord mail = new(1L, characterId, "Alda", recipientId, "Bob", "hello", 25L, [sword], nowMs + 60_000L);
        (await stores.Mail.SendAsync(new MailSendCommit(Guid.NewGuid(), character with { Gold = 475L }, mail, 10, 50, nowMs))
            .ConfigureAwait(true)).Should().Be(MailResultCode.Ok);

        AuctionListingRecord listing = new(0L, characterId, accountId, "Alda", sword, 1, 2, 300L, nowMs + 60_000L);
        (await stores.Auction.CommitAsync(new AuctionCommit(
            Guid.NewGuid(), AuctionRequestKind.Create, character with { Gold = 460L }, listing, characterId, accountId, 0L, 10, nowMs))
            .ConfigureAwait(true)).Should().Be(AuctionResultCode.Ok);

        await stores.Social.Guilds.SaveGuildAsync(new GuildRecord(
            guildId, "Wardens", "WD", now,
            [new GuildMember(characterId, "Alda", GuildRank.Leader)], "Welcome")).ConfigureAwait(true);

        CarbonDatabase reopened = database.Reopen();
        AccountRecord? loadedAccount = await reopened.Accounts.FindByUsernameAsync("HERO").ConfigureAwait(true);
        loadedAccount.Should().NotBeNull();
        loadedAccount!.Id.Should().Be(accountId);

        CharacterRecord? loadedCharacter = await reopened.Characters.FindByIdAsync(characterId).ConfigureAwait(true);
        loadedCharacter.Should().NotBeNull();
        loadedCharacter!.Gold.Should().Be(460L);

        IReadOnlyList<ChunkDeltaRecord> chunks = await reopened.ChunkDeltas.LoadAllAsync().ConfigureAwait(true);
        chunks.Should().ContainSingle(c => c.ChunkX == 3 && c.ChunkY == -4 && c.Revision == 7U);

        MailInbox inbox = await reopened.Mail.ListAsync(recipientId, 0, 10, nowMs).ConfigureAwait(true);
        inbox.Mails.Should().ContainSingle(m => m.Text == "hello" && m.Gold == 25L);

        AuctionSearchResult search = await reopened.Auction.SearchAsync(
            new AuctionFilter(0, default, AuctionLimits.Any, AuctionSort.EndingSoon, []), nowMs).ConfigureAwait(true);
        search.Listings.Should().ContainSingle(l => l.SellerName == "Alda" && l.Price == 300L);

        IReadOnlyList<GuildRecord> guilds = await reopened.Social.Guilds.LoadGuildsAsync().ConfigureAwait(true);
        guilds.Should().ContainSingle(g => g.GuildId == guildId && g.Name == "Wardens");
    }

    [Fact]
    public async Task Backup_WritesSnapshotRestoresIntoCleanDirectory_AndPrunesOlderFiles()
    {
        DirectoryInfo temp = Directory.CreateTempSubdirectory("carbon-nalix-backup-");
        try
        {
            string dbDir = Path.Combine(temp.FullName, "db");
            string backupDir = Path.Combine(temp.FullName, "backups");
            ManualClock clock = new(new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero));
            byte[] secret = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16];

            string third;
            using (CarbonDatabase db = CarbonDatabase.OpenDirectory(dbDir))
            {
                _ = await db.GameplaySecrets.GetOrCreateAsync(secret).ConfigureAwait(true);
                DatabaseBackup backup = db.CreateBackup(backupDir, keep: 2, clock);

                _ = await backup.WriteAsync().ConfigureAwait(true);
                clock.Advance(TimeSpan.FromSeconds(1));
                string second = await backup.WriteAsync().ConfigureAwait(true);
                clock.Advance(TimeSpan.FromSeconds(1));
                third = await backup.WriteAsync().ConfigureAwait(true);

                File.Exists(third).Should().BeTrue();
                Directory.GetFiles(backupDir).Should().BeEquivalentTo([second, third]);
            }

            string restoreDir = Path.Combine(temp.FullName, "restored");
            _ = Directory.CreateDirectory(restoreDir);
            File.Copy(third, Path.Combine(restoreDir, "snap_00000000000000000001.dat"));

            using CarbonDatabase restored = CarbonDatabase.OpenDirectory(restoreDir);
            (await restored.GameplaySecrets.GetOrCreateAsync(new byte[16]).ConfigureAwait(true)).Should().Equal(secret);
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task DatabaseGuard_RefusesForeignDirectory_WithoutModifyingExistingFiles()
    {
        DirectoryInfo temp = Directory.CreateTempSubdirectory("carbon-nalix-guard-");
        try
        {
            string foreignFile = Path.Combine(temp.FullName, "notes.txt");
            await File.WriteAllTextAsync(foreignFile, "untouched").ConfigureAwait(true);

            Action act = () => CarbonDatabase.OpenDirectory(temp.FullName);

            _ = act.Should().Throw<SchemaVersionException>();
            Directory.GetFiles(temp.FullName).Should().Equal(foreignFile);
            (await File.ReadAllTextAsync(foreignFile).ConfigureAwait(true)).Should().Be("untouched");
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task MultiTableCommit_WhenBroken_RollsBackAtomically()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        Guid accountId = Guid.NewGuid();
        Guid senderId = Guid.NewGuid();
        Guid recipientId = Guid.NewGuid();
        DateTimeOffset now = ManualClock.DefaultStart;
        long nowMs = now.ToUnixTimeMilliseconds();

        (await stores.Accounts.TryCreateAsync(new AccountRecord(
            accountId, "sender", "SENDER", new PasswordVerifier("v1"), now, IsBanned: false)).ConfigureAwait(true)).Should().BeTrue();
        CharacterRecord sender = new(senderId, accountId, "Alda", 0UL, default, 0f, 0f, 100f, 100f, 0, [], now, Gold: 1_000L);
        CharacterRecord recipient = new(recipientId, accountId, "Bob", 0UL, default, 0f, 0f, 100f, 100f, 0, [], now, Gold: 0L);
        (await stores.Characters.TryCreateAsync(sender).ConfigureAwait(true)).Should().BeTrue();
        (await stores.Characters.TryCreateAsync(recipient).ConfigureAwait(true)).Should().BeTrue();

        database.Break("characters", "UPDATE");
        MailRecord letter = new(1L, senderId, "Alda", recipientId, "Bob", "atomic", 100L, [], nowMs + 60_000L);
        Func<Task> send = () => stores.Mail.SendAsync(new MailSendCommit(Guid.NewGuid(), sender with { Gold = 800L }, letter, 5, 10, nowMs));

        _ = await send.Should().ThrowAsync<InvalidOperationException>().ConfigureAwait(true);

        database.Repair();
        (await stores.Characters.FindByIdAsync(senderId).ConfigureAwait(true))!.Gold.Should().Be(1_000L);
        (await stores.Mail.ListAsync(recipientId, 0, 10, nowMs).ConfigureAwait(true)).Total.Should().Be(0);
    }
}
