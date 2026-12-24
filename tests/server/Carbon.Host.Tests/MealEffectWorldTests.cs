// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A finished meal cleanses and grants what its item says, as a potion does.</summary>
public sealed class MealEffectWorldTests
{
    private const ulong Conn = 901UL;
    private const ushort HeartyMealId = 20;
    private const ushort PoisonedId = 1;

    [Theory]
    [InlineData("cavern_mushroom_stew", 1)]
    [InlineData("spiced_hunter_roast", 2)]
    public async Task FinishedMeal_GrantsItsEffectAndCleanses(string food, int level)
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using PersistenceStores stores = await database.OpenMigratedAsync().ConfigureAwait(true);
        StatusRecordingSink sink = new();
        AuthoritativeWorld world = new(
            1337UL,
            32f,
            0.0008f,
            30,
            stores.ChunkDeltas,
            database.Characters,
            sink,
            economy: EconomyWhereTheMealCleansesPoison(food),
            entropy: TestGameplayEntropy.Create(1337UL));
        await world.InitializeFromStoreAsync().ConfigureAwait(true);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(world.Economy!.Items.ResolveId(food), 1));
        CharacterRecord record = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Eater",
            1,
            default,
            world.DefaultSpawnWorldPosition.X,
            world.DefaultSpawnWorldPosition.Y,
            100f,
            100f,
            0,
            InventoryBinaryCodec.Serialize(bag),
            DateTimeOffset.UtcNow,
            NeedsFood: 20f,
            StatusEffects: "v1;poisoned:30000:1:1");
        world.TryEnterWorld(Conn, record).Status.Should().Be(OpStatus.Ok);
        world.StepFixedTick();
        sink.StatusSyncs.Last().Entries.Should().Contain(e => e.EffectId == PoisonedId);

        world.EnqueueAttackInput(Conn, 0UL, new Vector2(world.DefaultSpawnWorldPosition.X + 32f, world.DefaultSpawnWorldPosition.Y), 0)
            .Should().Be(OpStatus.Ok);
        for (int i = 0; i < 8 * 30; i++)
        {
            world.StepFixedTick();
        }

        sink.StatusSyncs.Last().Entries.Should().ContainSingle(e => e.EffectId == HeartyMealId).Which.Level.Should().Be((byte)level);
        sink.StatusSyncs.Last().Entries.Should().NotContain(e => e.EffectId == PoisonedId);
    }

    // No shipped meal cleanses, so the test gives one the cleansing a potion can have.
    private static GameEconomy EconomyWhereTheMealCleansesPoison(string food)
    {
        string dir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        string items = File.ReadAllText(Path.Combine(dir, GameEconomy.ItemsFile));
        string code = $"\"code\": \"{food}\",";
        items.Should().Contain(code);
        return GameEconomy.Load(
            items.Replace(code, code + " \"cleansesStatusEffects\": [\"poisoned\"],", StringComparison.Ordinal),
            File.ReadAllText(Path.Combine(dir, GameEconomy.RecipesFile)),
            File.ReadAllText(Path.Combine(dir, GameEconomy.EconomyFile)),
            File.ReadAllText(Path.Combine(dir, GameEconomy.CraftingFeesFile)),
            File.ReadAllText(Path.Combine(dir, GameEconomy.LootFile)));
    }
}
