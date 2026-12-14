// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Identity;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Infrastructure.Security;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Nalix.Abstractions.Primitives;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class SqlitePersistenceRoundTripTests
{
    [Fact]
    public async Task RegisterLoginCharactersAndChunkDeltas_ShouldRoundTripThroughSqlite()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-host-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            SqliteSchemaMigrator migrator = new(factory);
            await migrator.MigrateAsync().ConfigureAwait(true);
            await migrator.MigrateAsync().ConfigureAwait(true);

            SqliteAccountStore accounts = new(factory);
            SqliteCharacterStore characters = new(factory);
            SqliteChunkDeltaStore chunks = new(factory);
            Pbkdf2PasswordHasher hasher = new();
            using AuthService auth = new(accounts, characters, hasher);

            AuthOutcome registered = await auth.RegisterAsync("alice", "secret-pass", WireProtocol.Version).ConfigureAwait(true);
            registered.Status.Should().Be(AuthStatus.Ok);
            registered.AccountId.Should().NotBe(Guid.Empty);

            AuthOutcome duplicate = await auth.RegisterAsync("alice", "secret-pass", WireProtocol.Version).ConfigureAwait(true);
            duplicate.Status.Should().Be(AuthStatus.AccountExists);

            AuthOutcome badPass = await auth.LoginAsync("alice", "wrong-pass", WireProtocol.Version).ConfigureAwait(true);
            badPass.Status.Should().Be(AuthStatus.InvalidCredentials);

            AuthOutcome badVersion = await auth.LoginAsync("alice", "secret-pass", 999).ConfigureAwait(true);
            badVersion.Status.Should().Be(AuthStatus.ProtocolMismatch);

            AuthOutcome loggedIn = await auth.LoginAsync("alice", "secret-pass", WireProtocol.Version).ConfigureAwait(true);
            loggedIn.Status.Should().Be(AuthStatus.Ok);
            loggedIn.AccountId.Should().Be(registered.AccountId);

            CharacterLook look = new(1, 0, [2, 3, 1, 2]);
            CharacterCreateOutcome created = await auth.CreateCharacterAsync(loggedIn.AccountId, "ranger", look, 128f, 256f).ConfigureAwait(true);
            created.Succeeded.Should().BeTrue();
            created.Character.Should().NotBeNull();

            CharacterRecord progressed = created.Character! with
            {
                Power = 4_000UL,
                Potential = 240UL,
                CurrentMana = 62f,
                MaxMana = 110f,
                CurrentStamina = 74f,
                MaxStamina = 118f,
                StatusEffects = "v1;poisoned:4000:2:3;rested:600000:1:1",
            };
            await characters.SaveBatchAsync([progressed]).ConfigureAwait(true);

            IReadOnlyList<CharacterRecord> roster = await auth.ListCharactersAsync(loggedIn.AccountId).ConfigureAwait(true);
            roster.Should().ContainSingle(c =>
                c.Name == "ranger" &&
                c.Look == look &&
                c.Power == 4_000UL &&
                c.Potential == 240UL &&
                c.CurrentMana == 62f &&
                c.MaxMana == 110f &&
                c.CurrentStamina == 74f &&
                c.MaxStamina == 118f &&
                c.StatusEffects == "v1;poisoned:4000:2:3;rested:600000:1:1");

            CharacterRecord? unauthorizedLookup = await auth.FindOwnedCharacterAsync(Guid.NewGuid(), created.Character!.Id).ConfigureAwait(true);
            unauthorizedLookup.Should().BeNull();

            byte[] payload = [1, 2, 3, 4, 42];
            ChunkDeltaRecord delta = new(3, -2, 7U, 12, payload, DateTimeOffset.UtcNow);
            await chunks.SaveBatchAsync([delta]).ConfigureAwait(true);

            IReadOnlyList<ChunkDeltaRecord> loaded = await chunks.LoadAllAsync().ConfigureAwait(true);
            loaded.Should().ContainSingle(d => d.ChunkX == 3 && d.ChunkY == -2 && d.Revision == 7U && d.Payload.Length == 5);

            // RBAC role, ban flag, and token revocation (ADR-065).
            SqliteRememberTokenStore tokens = new(factory);
            Bytes32 tokenHash = new([.. new byte[32]]);
            await tokens.InsertAsync(new RememberTokenRecord(tokenHash, registered.AccountId, DateTimeOffset.UtcNow.AddDays(7)), 5).ConfigureAwait(true);

            (await accounts.SetRoleAsync(registered.AccountId, "gm").ConfigureAwait(true)).Should().BeTrue();
            (await accounts.SetBannedAsync(registered.AccountId, true).ConfigureAwait(true)).Should().BeTrue();
            AccountRecord? moderated = await accounts.FindByIdAsync(registered.AccountId).ConfigureAwait(true);
            moderated.Should().NotBeNull();
            moderated!.RoleId.Should().Be("gm");
            moderated.IsBanned.Should().BeTrue();

            _ = await tokens.RevokeAccountAsync(registered.AccountId).ConfigureAwait(true);
            (await tokens.FindAsync(tokenHash).ConfigureAwait(true)).Should().BeNull();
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

    [Fact]
    public async Task TryCreateCharacter_CaseInsensitiveNameCollision_ReturnsFalseWithoutThrowing()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-host-case-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchemaMigrator(factory).MigrateAsync().ConfigureAwait(true);

            SqliteAccountStore accounts = new(factory);
            SqliteCharacterStore characters = new(factory);
            Guid accountId = Guid.NewGuid();
            (await accounts.TryCreateAsync(new AccountRecord(accountId, "owner", "OWNER", Bytes32.Zero, [1, 2], DateTimeOffset.UtcNow, false)).ConfigureAwait(true))
                .Should().BeTrue();

            CharacterRecord first = new(Guid.NewGuid(), accountId, "Alice", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UtcNow);
            CharacterRecord collision = new(Guid.NewGuid(), accountId, "alice", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UtcNow);

            (await characters.TryCreateAsync(first).ConfigureAwait(true)).Should().BeTrue();
            (await characters.TryCreateAsync(collision).ConfigureAwait(true)).Should().BeFalse();

            IReadOnlyList<CharacterRecord> roster = await characters.ListByAccountAsync(accountId).ConfigureAwait(true);
            roster.Should().ContainSingle().Which.Name.Should().Be("Alice");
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

    [Fact]
    public async Task SqliteConnectionFactory_EnablesWalAndForeignKeys_AcrossRepeatedOpens()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-wal-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory fileFactory = new($"Data Source={dbPath}");
            for (int i = 0; i < 3; i++)
            {
                using SqliteConnection conn = await fileFactory.OpenAsync().ConfigureAwait(true);
                using SqliteCommand walCmd = conn.CreateCommand();
                walCmd.CommandText = "PRAGMA journal_mode;";
                string? journalMode = (string?)await walCmd.ExecuteScalarAsync().ConfigureAwait(true);
                _ = journalMode.Should().BeEquivalentTo("wal");

                using SqliteCommand fkCmd = conn.CreateCommand();
                fkCmd.CommandText = "PRAGMA foreign_keys;";
                long fkEnabled = (long)(await fkCmd.ExecuteScalarAsync().ConfigureAwait(true) ?? 0L);
                _ = fkEnabled.Should().Be(1L);
            }

            using SqliteConnectionFactory memFactory = new("Data Source=carbon_mem_test;Mode=Memory;Cache=Shared");
            for (int i = 0; i < 2; i++)
            {
                using SqliteConnection conn = await memFactory.OpenAsync().ConfigureAwait(true);
                using SqliteCommand fkCmd = conn.CreateCommand();
                fkCmd.CommandText = "PRAGMA foreign_keys;";
                long fkEnabled = (long)(await fkCmd.ExecuteScalarAsync().ConfigureAwait(true) ?? 0L);
                _ = fkEnabled.Should().Be(1L);
            }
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
