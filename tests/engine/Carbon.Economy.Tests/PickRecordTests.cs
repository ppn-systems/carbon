// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.ObjectModel;
using System.Linq;
using Carbon.Economy.Config;
using Carbon.Economy.Fishing;
using Carbon.Economy.Loot;
using Carbon.Economy.LuckyWheel;
using Carbon.Economy.Trading;
using Carbon.Economy.Treasure;
using Carbon.Items.Definitions;
using Carbon.Items.LuckyWheel;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>
/// What each weighted roller of the economy picks from fixed seeds, on tables of the test's own, so that tuning the
/// shipped numbers moves nothing here. Each result also holds the next number of the stream: a roller that draws more
/// or fewer numbers changes the record.
/// </summary>
public sealed class PickRecordTests
{
    private static ItemCatalog Items => ShippedConfig.Items;

    [Fact]
    public void TraderStockRoller_FixedSeeds_PicksAsRecorded()
    {
        TraderProfile profile = new()
        {
            Id = "record",
            Slots = 4,
            PriceVariancePercent = 10,
            PriceMarkupPercent = 5,
            RestockSeconds = 60,
            RestockJitterSeconds = 0,
            Entries = new ReadOnlyCollection<TraderStockEntry>(
            [
                new(1U, 50, 1, 3, 0),
                new(2U, 25, 2, 2, 0),
                new(3U, 10, 1, 9, 1),
                new(4U, 5, 1, 1, 0, Guaranteed: true),
                new(5U, 40, 1, 4, 2),
                new(6U, 1, 1, 2, 0),
                new(7U, 15, 3, 6, 0),
            ]),
        };
        GameplayKey key = TestGameplayKeys.Key(203UL);

        string digest = PickRecord.Of(seed =>
        {
            Span<TraderStockSlot> slots = stackalloc TraderStockSlot[8];
            int count = TraderStockRoller.Roll(profile, in key, traderKey: seed, epoch: (long)(seed * 7), style: (byte)(seed % 2), slots);
            return string.Join(';', slots[..count].ToArray());
        });

        digest.Should().Be("21C584C1901120C4950EBC10AE059286B6B551D4AF674B1BE893A93BD00B14FA");
    }

    [Fact]
    public void FishingTable_FixedSeeds_PicksAsRecorded()
    {
        FishingDocument document = new()
        {
            Version = 1,
            CastRangeTiles = 4f,
            ReelWindowSeconds = 1f,
            Rods = [new() { Item = "wood_rod", MinWaitSeconds = 2f, MaxWaitSeconds = 4f, Zone = 0.3f, Sizes = [1, 0, 0, 0] }],
            Fight = new()
            {
                GaugeStart = 0.3f,
                FillSeconds = 6f,
                DrainSeconds = 6f,
                GraceSeconds = 1f,
                LongestSeconds = 40f,
                TypicalSeconds = 7f,
                Rise = 4f,
                Fall = 4f,
                TopSpeed = 1f,
                Bounce = 0.3f,
            },
            Fish =
            [
                Fish("bread", 50, 0, 24),
                Fish("berries", 30, 0, 24),
                Fish("wheat", 15, 6, 18),
                Fish("coconut", 5, 18, 6),
                Fish("cooked_meat", 1, 0, 24),
            ],
        };
        FishingTable table = FishingTable.Compile(document, Items);

        string digest = PickRecord.Of(seed =>
        {
            DeterministicRandom random = new(seed);
            uint fish = table.RollFish(WaterDepthTier.Shore, (int)(seed % 24), BiomeKind.LushPlains, 0, ref random);
            return $"{fish};{random.NextULong()}";
        });

        digest.Should().Be("5E44809B40B52B2D07BE976897F71C029243E349EF5A619125548697DD57F4B6");
    }

    [Fact]
    public void LootRoller_FixedSeeds_PicksAsRecorded()
    {
        LootTableDefinition definition = new()
        {
            Id = "record",
            MaxLevel = 20,
            Rolls = 4,
            NothingWeight = 30,
            Guaranteed = [new() { Item = "coal", Min = 1, Max = 3 }],
            Entries =
            [
                new() { Item = "bread", Weight = 50, Min = 1, Max = 4 },
                new() { Item = "berries", Weight = 25, Min = 2, Max = 2 },
                new() { Item = "wheat", Weight = 12, MinLevel = 10 },
                new() { Item = "rope", Weight = 8, MaxLevel = 5 },
                new() { Item = "cloth", Weight = 1 },
            ],
        };
        LootCatalog catalog = LootCatalog.Compile([definition], Items, new EconomyConfig());
        catalog.TryGet("record", out LootTable? table).Should().BeTrue();

        string digest = PickRecord.Of(seed =>
        {
            DeterministicRandom random = new(seed);
            LootPityState pity = default;
            Span<LootDrop> drops = stackalloc LootDrop[8];
            LootContext context = new((int)(seed % 20) + 1);
            LootRollOutcome outcome = LootRoller.Roll(table!, in context, ref random, ref pity, drops);
            return $"{string.Join(';', drops[..outcome.ItemCount].ToArray())};{random.NextULong()}";
        });

        digest.Should().Be("9D954C12D88EF5B5DA94F057376668450985D361329D5A54796C2F4457D50F99");
    }

    [Fact]
    public void LuckyWheel_FixedSeeds_PicksAsRecorded()
    {
        LuckyWheelTable wheel = LuckyWheelTable.LoadFromJson(ShippedConfig.Read("lucky_wheel.json"), Items);
        LuckyWheelOddsDocument document = new()
        {
            Version = 1,
            Wedges = [.. Enumerable.Range(0, wheel.Wedges.Length)
                .Select(i => new LuckyWheelWedgeOddsEntry { Code = wheel.Wedges[i].Code, Weight = (i * 37 % 101) + 1 })],
        };
        LuckyWheelOddsTable odds = LuckyWheelOddsTable.Compile(document, wheel);

        string digest = PickRecord.Of(seed =>
        {
            DeterministicRandom random = new(seed);
            byte index = LuckyWheelRoller.Roll(wheel, odds, ref random).Index;
            return $"{index};{random.NextULong()}";
        });

        digest.Should().Be("371030DD426F370D2D11030D48C5D9BCD638C01CCF27D77FD27D15AC5A625D0A");
        odds.PickByRoll(wheel, -5).Index.Should().Be(0, "a roll below the weights is the first wedge");
        odds.PickByRoll(wheel, odds.TotalWeight + 5).Index.Should().Be((byte)(wheel.Wedges.Length - 1), "and one above, the last");
    }

    [Fact]
    public void TreasureTable_FixedSeeds_PicksAsRecorded()
    {
        TreasureDocument document = new()
        {
            Version = 1,
            CircleRadiusTiles = 16,
            DigSeconds = 2f,
            FindRadiusTiles = 1f,
            VeryNearTiles = 4f,
            NearTiles = 12f,
            MinDistanceTiles = 10,
            MaxDistanceTiles = 100,
            GuardLeashTiles = 10f,
            GuardAwaySeconds = 5f,
            MinGuards = 1,
            MaxGuards = 2,
            CryptRefillHours = 1f,
            SeaPlaces = new() { MinGuards = 3, MaxGuards = 5, Guards = ["reef_siren"], HealthShare = 1f, DamageShare = 1f, AggroTiles = 5, RaiseTiles = 40, LeaveTiles = 56, LeashTiles = 12, RefillHours = 2f },
            MineBands = [new() { Crypt = [new() { Item = "coal", Weight = 1, Min = 1, Max = 1 }], Cache = [new() { Item = "coal", Weight = 1, Min = 1, Max = 1 }] }],
            GreatRocks = new() { Bands = [new() { Fallback = new() { Item = "coal", Quantity = 1 }, Contents = [new() { Weight = 100 }] }] },
            Maps =
            [
                new()
                {
                    Item = "bread",
                    MinLevel = 1,
                    MinGold = 10,
                    MaxGold = 90,
                    MaterialRolls = 5,
                    Materials =
                    [
                        new() { Item = "coal", Weight = 40, Min = 1, Max = 5 },
                        new() { Item = "rope", Weight = 20, Min = 1, Max = 1 },
                        new() { Item = "cloth", Weight = 7, Min = 2, Max = 4 },
                        new() { Item = "wheat", Weight = 1, Min = 1, Max = 2 },
                    ],
                },
            ],
        };
        TreasureTable table = TreasureTable.LoadFromJson(
            System.Text.Json.JsonSerializer.Serialize(document, Serialization.EconomyJsonContext.Default.TreasureDocument), Items);

        string digest = PickRecord.Of(seed =>
        {
            DeterministicRandom random = new(seed);
            Span<TreasureDrop> drops = stackalloc TreasureDrop[TreasureTable.MaxDrops];
            int count = table.Roll(table.Maps[0], ref random, drops, out long gold);
            return $"{gold};{string.Join(';', drops[..count].ToArray())};{random.NextULong()}";
        });

        digest.Should().Be("4FD3572E8FBC6E7A87D70AD24C1CEA5F5390D45D41C96C854D4A7B070BF8F04F");
    }

    private static FishingFishEntry Fish(string item, int weight, int from, int to) =>
        new() { Item = item, Weight = weight, Tiers = [.. Enum.GetNames<WaterDepthTier>()[1..]], FromHour = from, ToHour = to, MinRod = "wood_rod", Difficulty = 1, Temperament = "calm", MinGrams = 1, MaxGrams = 2 };
}
