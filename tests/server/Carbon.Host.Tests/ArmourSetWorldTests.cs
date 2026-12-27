// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>ADR-087 through the authoritative world: the regeneration bonus applies from the moment a player enters.</summary>
public sealed class ArmourSetWorldTests
{
    [Fact]
    public async Task EnterWorld_WearingTwoLeatherPieces_RegeneratesStaminaFivePercentFasterFromTheStart()
    {
        float one = await RegeneratedAsync("leather_cap").ConfigureAwait(true);
        float two = await RegeneratedAsync("leather_cap", "leather_tunic").ConfigureAwait(true);

        one.Should().BeGreaterThan(0f);
        (two / one).Should().BeApproximately(1.05f, 1e-3f);
    }

    private static async Task<float> RegeneratedAsync(params string[] armor)
    {
        const ulong conn = 936UL;
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-armour-set-{Guid.NewGuid():N}.db");
        using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
        try
        {
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(false);
            SqlAccountStore accounts = new(new SqliteDatabase(factory));
            SqlCharacterStore characters = new(new SqliteDatabase(factory));
            DateTimeOffset now = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);
            Guid accountId = Guid.NewGuid();
            _ = await accounts.TryCreateAsync(new AccountRecord(accountId, "wearer", "WEARER", new PasswordVerifier(string.Empty), now, false)).ConfigureAwait(false);
            AuthoritativeWorld world = TestWorld.Create(new RecordingOutboundSink(), d => d with
            {
                ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(factory)),
                CharacterStore = characters,
                WorldRows = new InMemoryWorldRowsStore(characters: characters, chunks: new SqlChunkDeltaStore(new SqliteDatabase(factory))),
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
            await world.InitializeFromStoreAsync().ConfigureAwait(false);

            ItemRules rules = ItemRules.LoadShippedDefaults();
            InventoryContainer inventory = new(PlayerInventoryLayout.TotalCapacity);
            for (int i = 0; i < armor.Length; i++)
            {
                inventory.SetSlot(PlayerInventoryLayout.HeadSlot + i, new ItemSlot(rules.ItemCatalog.ResolveId(armor[i]), 1, 0, 100f));
            }

            CharacterRecord hero = new(
                Guid.NewGuid(), accountId, "Wearer", Power: 100UL, Look: default,
                PositionX: world.DefaultSpawnWorldPosition.X, PositionY: world.DefaultSpawnWorldPosition.Y,
                CurrentHealth: 100f, MaxHealth: 100f, SelectedHotbarSlot: 0,
                InventoryBlob: InventoryBinaryCodec.Serialize(inventory), UpdatedAtUtc: now, Flags: CharacterTraits.StarterLoadoutGranted,
                CurrentStamina: 0f);
            _ = await characters.TryCreateAsync(hero).ConfigureAwait(false);
            world.TryEnterWorld(conn, hero).Status.Should().Be(OpStatus.Ok);
            for (int i = 0; i < 30; i++)
            {
                world.StepFixedTick();
            }

            world.LeaveWorld(conn).Should().BeTrue();
            world.TryGetPendingCharacterSnapshot(hero.Id, out CharacterRecord? saved).Should().BeTrue();
            return saved!.CurrentStamina;
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(dbPath);
        }
    }
}
