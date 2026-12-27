// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Carbon.Contracts.Items.Inventory;
using Carbon.Economy.Currency;
using Carbon.Economy.Trading;
using Carbon.Economy.Vendor;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The wandering trader's secret schedule and rare wares (ADR-089).</summary>
public sealed class WanderingTraderTests
{
    private const int Window = 2 * 60 * 60;

    private static readonly GameplayKey s_key = Key(1);

    private static readonly TraderCatalog s_catalog =
        TraderCatalog.LoadFromJson(ShippedConfig.Read("traders.json"), ShippedConfig.Items, ShippedConfig.Economy);

    [Fact]
    public void Schedule_SameInputs_GivesTheSameVisitInsideTheWindow()
    {
        for (long window = 0; window < 500; window++)
        {
            bool first = WanderingSchedule.TryGetVisit(s_key, 77UL, window, Window, out long a);
            bool second = WanderingSchedule.TryGetVisit(s_key, 77UL, window, Window, out long b);

            (second, b).Should().Be((first, a), "a restarted server computes the same schedule");
            if (first)
            {
                a.Should().BeInRange(window * Window, ((window + 1) * Window) - WanderingSchedule.VisitSeconds);
            }
        }
    }

    [Fact]
    public void Schedule_OverManyWindows_VisitsAboutFifteenPercent() =>
        Visits(s_key, 77UL, 40_000).Count(v => v >= 0).Should().BeInRange((int)(40_000 * 0.14), (int)(40_000 * 0.16));

    [Fact]
    public void Schedule_DiffersByVillageAndBySecret()
    {
        long[] home = Visits(s_key, 77UL, 2_000);

        Visits(s_key, 78UL, 2_000).Should().NotEqual(home, "each village has its own visits");

        // The key is the server secret: nothing public, the world seed included, gives the schedule (ADR-026).
        Visits(Key(2), 77UL, 2_000).Should().NotEqual(home);
    }

    [Fact]
    public void Wares_EveryRoll_CostsTwoToThreeTimesTheListPriceForGold()
    {
        s_catalog.TryGet(TraderProfiles.Wanderer, out TraderProfile profile).Should().BeTrue();
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy, ShippedConfig.CraftingFees);
        Span<TraderStockSlot> slots = stackalloc TraderStockSlot[TraderCatalog.MaxSlots];
        HashSet<uint> seen = [];
        for (long epoch = 0; epoch < 500; epoch++)
        {
            int count = TraderStockRoller.Roll(profile, s_key, 77UL, epoch, 0, slots);
            count.Should().Be(5);
            for (int i = 0; i < count; i++)
            {
                slots[i].Quantity.Should().BeInRange(1, 3);
                long list = prices.GetListPrice(slots[i].ItemId, ushort.MaxValue);
                TraderStockRoller.UnitPrice(prices, slots[i], ushort.MaxValue).Should().BeInRange(2 * list, 3 * list);
                _ = seen.Add(slots[i].ItemId);
            }
        }

        seen.Should().BeEquivalentTo(profile.Entries.Select(e => e.ItemId), "every ware was priced");
        profile.Currency.Should().Be(CurrencyKind.Gold);
    }

    [Fact]
    public void Wares_HoldNoWeaponArmourOrBossOnlyItem()
    {
        s_catalog.TryGet(TraderProfiles.Wanderer, out TraderProfile profile).Should().BeTrue();
        HashSet<string> boss = ["leviathan", "crimson_overlord", "glacial_titan", "elder_rootwarden", "mire_matriarch",
            "tempest_roc", "sun_scarab_pharaoh", "tidecaller_hydra", "gnoll_warchief", "boss_crypt_warden"];
        HashSet<string> fromBoss = [];
        HashSet<string> fromElsewhere = [];
        using JsonDocument loot = JsonDocument.Parse(ShippedConfig.Read("loot.json"));
        foreach (JsonElement table in loot.RootElement.GetProperty("tables").EnumerateArray())
        {
            HashSet<string> target = boss.Contains(table.GetProperty("id").GetString()!) ? fromBoss : fromElsewhere;
            foreach (JsonElement entry in table.GetProperty("entries").EnumerateArray())
            {
                if (entry.TryGetProperty("item", out JsonElement item))
                {
                    _ = target.Add(item.GetString()!);
                }
            }
        }

        fromBoss.ExceptWith(fromElsewhere);
        foreach (TraderStockEntry entry in profile.Entries)
        {
            ShippedConfig.Items.TryGet(entry.ItemId, out ItemCatalogEntry? item).Should().BeTrue();
            item!.Category.Should().NotBe(ItemCategory.Weapon).And.NotBe(ItemCategory.Armor);
            fromBoss.Should().NotContain(item.Code);
        }
    }

    [Fact]
    public void Wares_AreNeverBoughtBack()
    {
        s_catalog.TryGet(TraderProfiles.Wanderer, out TraderProfile profile).Should().BeTrue();
        PriceBook prices = new(ShippedConfig.Items, ShippedConfig.Economy, ShippedConfig.CraftingFees);

        profile.BuyRatioPercent.Should().Be(0);
        foreach (TraderStockEntry entry in profile.Entries)
        {
            prices.GetSellPrice(entry.ItemId, profile).Should().Be(0);
        }
    }

    private static long[] Visits(GameplayKey key, ulong village, int windows)
    {
        long[] visits = new long[windows];
        for (int w = 0; w < windows; w++)
        {
            visits[w] = WanderingSchedule.TryGetVisit(key, village, w, Window, out long at) ? at : -1;
        }

        return visits;
    }

    private static GameplayKey Key(byte fill)
    {
        byte[] bytes = new byte[GameplayKey.SizeInBytes];
        Array.Fill(bytes, fill);
        return GameplayKey.FromBytes(bytes);
    }
}
