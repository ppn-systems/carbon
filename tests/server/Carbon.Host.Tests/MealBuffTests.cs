// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Containers;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The one food buff a player holds: which dish gives what, how strong it may be and what ends it.</summary>
public sealed class MealBuffTests
{
    private const ulong Conn = 911UL;
    private const string MealGroup = "meal";

    private static readonly string s_config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(s_config);
    private static readonly StatusEffectCatalog s_statuses = StatusEffectCatalog.LoadFromJson(Read("status_effects.json"));
    private static readonly NeedsConfig s_needs = NeedsConfig.LoadFromJson(Read("needs.json"));
    private static readonly FoodCatalog s_foods = FoodCatalog.LoadFromJson(Read("food.json"), s_needs.FoodMax);

    public static TheoryData<string, string, int> Dishes()
    {
        TheoryData<string, string, int> data = [];
        using JsonDocument food = JsonDocument.Parse(Read("food.json"));
        foreach (JsonElement entry in food.RootElement.EnumerateArray())
        {
            string code = entry.GetProperty("itemId").GetString()!;
            string quality = entry.GetProperty("quality").GetString()!;
            int seconds = quality == "raw" || code == "bread" ? 0 : quality == "simple" ? 300 : quality == "fine" ? 600 : 900;
            data.Add(code, quality, seconds);
        }

        // Drunk, not eaten, so it has no food.json row.
        data.Add("moonflower_elixir", "fine", 600);
        return data;
    }

    [Theory]
    [MemberData(nameof(Dishes))]
    public void EveryCookedDish_GivesOneFoodBuffForItsQuality_AndRawFoodGivesNone(string code, string quality, int seconds)
    {
        ItemArchetype item = Item(code);

        if (seconds == 0)
        {
            item.GrantsStatusEffect.Should().BeNull($"{code} ({quality}) is no cooked dish");
            return;
        }

        item.GrantsStatusEffect.Should().NotBeNull($"{code} is a cooked dish");
        s_statuses.TryGetByKey(item.GrantsStatusEffect!, out StatusEffectDefinition buff).Should().BeTrue();
        buff.Group.Should().Be(MealGroup);
        buff.Persist.Should().BeTrue();
        item.GrantsStatusDurationSeconds.Should().Be(seconds);
        buff.DurationSeconds.Should().BeGreaterThanOrEqualTo(seconds, "a relog cuts a persisted effect to its definition");
        if (code == "moonflower_elixir")
        {
            item.GrantsStatusEffect.Should().Be("focus");
        }
    }

    [Fact]
    public void NoMealButHeartyMeal_RaisesKillSpeedOrSurvivalByMoreThanFivePercent()
    {
        List<StatusEffectDefinition> meals = [];
        for (uint id = 1; id <= 64; id++)
        {
            if (s_statuses.TryGet(id, out StatusEffectDefinition definition) && definition.Group == MealGroup)
            {
                meals.Add(definition);
            }
        }

        meals.Select(m => m.Key).Should().BeEquivalentTo("hearty_meal", "vigor", "second_wind", "light_step", "focus");
        _ = s_statuses.TryGetByKey("hearty_meal", out StatusEffectDefinition hearty);

        foreach (StatusEffectDefinition meal in meals)
        {
            byte top = meal.MaxLevel;
            meal.DamageDealtMultiplierAt(top).Should().BeInRange(1f, 1.05f, $"{meal.Key} kills no more than 5% faster");
            meal.Magnitude.Should().Be(0f, $"{meal.Key} neither hurts nor heals by pulses");
            meal.ViewRadiusMultiplierAt(top).Should().Be(1f);

            // Health regeneration runs out of combat only, so no meal changes who survives a fight.
            if (meal.Key != "hearty_meal")
            {
                meal.HealthRegenMultiplierAt(top).Should().BeLessThan(hearty.HealthRegenMultiplierAt(1));
                meal.StaminaRegenMultiplierAt(top).Should().BeLessThan(hearty.StaminaRegenMultiplierAt(1));
                meal.MoveSpeedMultiplierAt(top).Should().BeInRange(1f, 1.05f);
            }
        }
    }

    [Theory]
    [InlineData("hearty_meal:100000:1:2", "cooked_meat", "vigor")]
    [InlineData("focus:600000:1:1", "vegetable_salad", "light_step")]
    [InlineData("vigor:900000:1:1", "stew", "vigor")]
    public async Task NewMeal_ReplacesTheOldOne_EvenAStrongerOrLongerOne(string held, string food, string expected)
    {
        ArgumentNullException.ThrowIfNull(held);
        using Fixture f = await Fixture.StartAsync("v1;" + held, food).ConfigureAwait(true);

        f.Eat();

        f.Meals().Should().ContainSingle().Which.Key.Should().Be(expected);
        if (held.StartsWith("vigor", StringComparison.Ordinal))
        {
            f.Meals().Single().Seconds.Should().BeInRange(590, 600, "the new dish's own time runs");
        }
    }

    [Fact]
    public async Task FoodBuff_SurvivesARelog_AndDeathClearsIt()
    {
        using Fixture f = await Fixture.StartAsync(string.Empty, "spiced_hunter_roast").ConfigureAwait(true);
        f.Eat();
        f.World.TrySnapshotAndLeaveForTransfer(Conn, out CharacterRecord? saved, out _, out _).Should().BeTrue();

        f.World.TryEnterWorld(Conn, saved!).Status.Should().Be(OpStatus.Ok);
        f.World.StepFixedTick();
        (string key, int seconds) = f.Meals().Single();
        key.Should().Be("hearty_meal");
        seconds.Should().BeGreaterThan(800, "the lavish quarter hour is kept, not cut to a shorter default");

        f.Kill();

        f.Meals().Should().BeEmpty();
    }

    private static string Read(string file) => File.ReadAllText(Path.Combine(s_config, file));

    private static ItemArchetype Item(string code)
    {
        _ = s_economy.ItemRules.Items.TryGet(s_economy.Items.ResolveId(code), out ItemArchetype? item).Should().BeTrue();
        return item!;
    }

    private sealed class Fixture : IDisposable
    {
        private readonly TestDatabase _database;
        private readonly PersistenceStores _stores;

        private Fixture(TestDatabase database, PersistenceStores stores, AuthoritativeWorld world)
        {
            _database = database;
            _stores = stores;
            this.World = world;
        }

        public AuthoritativeWorld World { get; }

        public static async Task<Fixture> StartAsync(string statuses, string food)
        {
            TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
            PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(false);
            AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
            {
                WorldSeed = 1337UL,
                TileSize = 32f,
                Frequency = 0.0008f,
                TickRate = 30,
                ChunkDeltaStore = stores.ChunkDeltas,
                CharacterStore = database.Characters,
                OutboundSink = new StatusRecordingSink(),
                Economy = s_economy,
                NeedsConfig = s_needs,
                FoodCatalog = s_foods,
                StatusEffects = s_statuses,
                Entropy = TestGameplayEntropy.Create(1337UL),
                Time = new ManualClock(),
            });
            await world.InitializeFromStoreAsync().ConfigureAwait(false);
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            bag.SetSlot(0, new ItemSlot(s_economy.Items.ResolveId(food), 1));
            world.TryEnterWorld(Conn, new CharacterRecord(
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
                ManualClock.DefaultStart,
                NeedsFood: 20f,
                StatusEffects: statuses)).Status.Should().Be(OpStatus.Ok);
            world.StepFixedTick();
            return new Fixture(database, stores, world);
        }

        public void Eat()
        {
            this.World.EnqueueAttackInput(Conn, 0UL, new Vector2(this.World.DefaultSpawnWorldPosition.X + 32f, this.World.DefaultSpawnWorldPosition.Y), 0)
                .Should().Be(OpStatus.Ok);
            for (int i = 0; i < 8 * 30; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public List<(string Key, int Seconds)> Meals()
        {
            PlayerState state = this.State();
            this.World.Simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(state.Entity, out StatusEffectBuffer? buffer).Should().BeTrue();
            List<(string, int)> meals = [];
            foreach (ActiveStatusEffect effect in buffer!.ActiveEffects)
            {
                if (s_statuses.TryGet(effect.EffectId, out StatusEffectDefinition definition) && definition.Group == MealGroup)
                {
                    meals.Add((definition.Key, (int)(effect.RemainingTicks / 30)));
                }
            }

            return meals;
        }

        public void Kill()
        {
            PlayerState state = this.State();
            Lock gate = (Lock)typeof(AuthoritativeWorld).GetField("_gate", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(this.World)!;
            lock (gate)
            {
                _ = typeof(AuthoritativeWorld).GetMethod("KillPlayerLocked", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(this.World, [state, 0UL, this.World.Simulation.Entities.GetTransform(state.Entity).Position, DeathCause.Unknown]);
            }
        }

        public void Dispose()
        {
            _stores.Dispose();
            _database.Dispose();
        }

        private PlayerState State()
        {
            this.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
            return state!;
        }
    }
}
