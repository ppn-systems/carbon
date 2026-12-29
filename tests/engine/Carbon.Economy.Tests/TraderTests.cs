// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Contracts.Items.Traders;
using Carbon.Economy.Currency;
using Carbon.Economy.Trading;
using Carbon.Economy.Vendor;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using Carbon.Testing;
using Carbon.Maps.Hydrology;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

public sealed class TraderTests
{
    private static readonly GameplayKey s_stockKey = TestGameplayKeys.Key(2026UL);
    private const long Now = 1_800_000_000L;

    private static readonly Lazy<TraderCatalog> s_catalog = new(() => TraderCatalog.LoadFromJson(ShippedConfig.Read("traders.json"), ShippedConfig.Items, ShippedConfig.Economy));
    private static readonly Lazy<PriceBook> s_prices = new(() => new PriceBook(ShippedConfig.Items, ShippedConfig.Economy, ShippedConfig.CraftingFees, s_catalog.Value));

    private static TraderCatalog Catalog => s_catalog.Value;

    private static PriceBook Prices => s_prices.Value;

    [Theory]
    [InlineData("wood_log", true)]
    [InlineData("river_perch", true)]
    [InlineData("reef_snapper", true)]
    [InlineData("old_boot", false)]
    [InlineData("raw_meat", true)]
    [InlineData("wolf_pelt", true)]
    [InlineData("berry_herb", true)]
    [InlineData("stone_chunk", true)]
    [InlineData("rope", true)]
    [InlineData("iron_sword", false)]
    [InlineData("iron_helmet", false)]
    [InlineData("rough_gem", false)]
    [InlineData("scroll_whirlwind", false)]
    [InlineData("war_horn", false)]
    [InlineData("warchief_fang_talisman", false)]
    public void Innkeeper_BuysWhatATravellerGathers_AndNoGear(string code, bool accepted)
    {
        Catalog.TryGet(TraderProfiles.Innkeeper, out TraderProfile innkeeper).Should().BeTrue();
        ShippedConfig.Items.TryGetByCode(code, out ItemCatalogEntry? item).Should().BeTrue();

        innkeeper.AcceptsItem(item!).Should().Be(accepted);
    }

    [Fact]
    public void Innkeeper_PaysLessThanItSellsFor_AndLessThanAVillageTraderOfTheSameGoods()
    {
        Catalog.TryGet(TraderProfiles.Innkeeper, out TraderProfile innkeeper).Should().BeTrue();
        foreach (ItemCatalogEntry item in ShippedConfig.Items.All)
        {
            foreach (TraderProfile other in Catalog.Profiles)
            {
                if (other.Id != innkeeper.Id && innkeeper.AcceptsItem(item) && other.AcceptsItem(item))
                {
                    innkeeper.BuyRatioPercent.Should().BeLessThan(other.BuyRatioPercent, $"{other.Id} buys {item.Code} too");
                }
            }
        }

        innkeeper.BuyRatioPercent.Should().BeLessThan(100 - innkeeper.PriceVariancePercent);
    }

    [Fact]
    public void Angler_BuysEveryCatch_AndPaysMoreForTheFishOfDeepWater()
    {
        Catalog.TryGet(TraderProfiles.Angler, out TraderProfile angler).Should().BeTrue();
        angler.BuyRatioPercent.Should().Be(35);
        // ADR-210 D6 asks 45 and the fishing ceiling allows no more than 37 (FishingTableTests).
        angler.PremiumBuyRatioPercent.Should().Be(37);

        const int nearerShore = (1 << (int)WaterDepthTier.Shore) | (1 << (int)WaterDepthTier.Shallow) | (1 << (int)WaterDepthTier.Medium);
        uint[] deep = [.. ShippedConfig.Fishing.Fish.ToArray()
            .Where(fish => (fish.TierMask & nearerShore) == 0)
            .Select(fish => fish.ItemId)];
        angler.PremiumItemIds.Should().BeEquivalentTo(deep);

        foreach (uint caught in ShippedConfig.Fishing.Fish.ToArray().Select(fish => fish.ItemId).Concat(ShippedConfig.Fishing.Rubbish.ToArray()))
        {
            ShippedConfig.Items.TryGet(caught, out ItemCatalogEntry? item).Should().BeTrue();
            angler.AcceptsItem(item!).Should().BeTrue("the angler buys {0}", item!.Code);
            long paid = Prices.GetSellPrice(caught, angler);
            paid.Should().BeLessThan(Prices.GetListPrice(caught), "he pays under the price of {0}", item.Code);
            foreach (TraderProfile other in Catalog.Profiles.Where(other => other.AcceptsItem(item)))
            {
                Prices.GetSellPrice(caught, other).Should().BeLessThanOrEqualTo(paid, "{0} pays no more than the angler for {1}", other.Id, item.Code);
            }
        }

        foreach (uint rubbish in ShippedConfig.Fishing.Rubbish.ToArray())
        {
            Prices.GetSellPrice(rubbish, angler).Should().Be(1L);
        }
    }

    [Fact]
    public void LoadFromJson_ShippedConfig_HasTheSpecializedProfiles()
    {
        Catalog.Profiles.Should().HaveCount(9);
        Catalog.TryGet("wanderer", out _).Should().BeTrue();
        Catalog.TryGet("innkeeper", out TraderProfile innkeeper).Should().BeTrue();
        innkeeper.BuyRatioPercent.Should().Be(25, "an innkeeper pays less than the village traders who buy the same goods");
        Catalog.TryGet("ore_broker", out TraderProfile oreBroker).Should().BeTrue();
        Catalog.TryGet("provisioner", out TraderProfile provisioner).Should().BeTrue();
        Catalog.TryGet("blacksmith", out TraderProfile smith).Should().BeTrue();
        Catalog.TryGet("merchant", out TraderProfile merchant).Should().BeTrue();
        Catalog.TryGet("general", out TraderProfile general).Should().BeTrue();
        Catalog.TryGet("scroll_merchant", out TraderProfile scrollMerchant).Should().BeTrue();

        oreBroker.BuyRatioPercent.Should().Be(35);
        provisioner.BuyRatioPercent.Should().Be(35);
        smith.BuyRatioPercent.Should().Be(30);
        merchant.BuyRatioPercent.Should().Be(35);
        general.BuyRatioPercent.Should().Be(30);
        scrollMerchant.BuyRatioPercent.Should().Be(0);
        scrollMerchant.Currency.Should().Be(CurrencyKind.Diamond);

        foreach (TraderProfile profile in Catalog.Profiles)
        {
            profile.Slots.Should().BeLessThanOrEqualTo(TraderCatalog.MaxSlots);
            profile.Entries.Should().NotBeEmpty();
        }
    }

    [Theory]
    [InlineData("""{ "profiles": [ { "id": "a", "slots": 1, "priceVariancePercent": 10, "restockMinutes": 30, "entries": [ { "item": "no_such_item", "min": 1, "max": 1 } ] } ] }""")]
    [InlineData("""{ "profiles": [ { "id": "a", "slots": 1, "priceVariancePercent": 60, "restockMinutes": 30, "entries": [ { "item": "bread", "min": 1, "max": 1 } ] } ] }""")]
    [InlineData("""{ "maxPriceVariancePercent": 80, "profiles": [] }""")]
    [InlineData("""{ "profiles": [ { "id": "a", "slots": 1, "priceVariancePercent": 10, "restockMinutes": 30, "entries": [ { "item": "bread", "min": 3, "max": 2 } ] } ] }""")]
    [InlineData("""{ "profiles": [ { "id": "a", "slots": 2, "priceVariancePercent": 10, "restockMinutes": 30, "entries": [ { "item": "bread", "min": 1, "max": 2 } ] } ] }""")]
    [InlineData("""{ "profiles": [ { "id": "a", "slots": 1, "priceVariancePercent": 10, "restockMinutes": 30, "restockJitterMinutes": 30, "entries": [ { "item": "bread", "min": 1, "max": 2 } ] } ] }""")]
    [InlineData("""{ "profiles": [ { "id": "a", "slots": 1, "priceVariancePercent": 10, "restockMinutes": 30, "entries": [ { "item": "bread", "min": 1, "max": 2, "styles": ["moon"] } ] } ] }""")]
    [InlineData("""{ "profiles": [ { "id": "a", "slots": 1, "priceVariancePercent": 10, "restockMinutes": 30, "acceptCategories": ["spacecraft"], "entries": [ { "item": "bread", "min": 1, "max": 1 } ] } ] }""")]
    [InlineData("""{ "profiles": [ { "id": "a", "slots": 1, "priceVariancePercent": 10, "restockMinutes": 30, "acceptItems": ["no_such_item"], "entries": [ { "item": "bread", "min": 1, "max": 1 } ] } ] }""")]
    [InlineData("""{ "profiles": [ { "id": "a", "slots": 1, "priceVariancePercent": 10, "restockMinutes": 30, "excludeItems": ["no_such_item"], "entries": [ { "item": "bread", "min": 1, "max": 1 } ] } ] }""")]
    [InlineData("""{ "profiles": [ { "id": "a", "slots": 1, "buyRatioPercent": -1, "priceVariancePercent": 10, "restockMinutes": 30, "entries": [ { "item": "bread", "min": 1, "max": 1 } ] } ] }""")]
    [InlineData("""{ "profiles": [ { "id": "a", "slots": 1, "priceMarkupPercent": -1, "priceVariancePercent": 10, "restockMinutes": 30, "entries": [ { "item": "bread", "min": 1, "max": 1 } ] } ] }""")]
    [InlineData("""{ "profiles": [ { "id": "a", "slots": 1, "buyRatioPercent": 100, "priceVariancePercent": 10, "restockMinutes": 30, "entries": [ { "item": "bread", "min": 1, "max": 1 } ] } ] }""")]
    [InlineData("""{ "maxPriceVariancePercent": 50, "profiles": [ { "id": "a", "slots": 1, "buyRatioPercent": 60, "priceVariancePercent": 10, "restockMinutes": 30, "entries": [ { "item": "bread", "min": 1, "max": 1 } ] } ] }""")]
    [InlineData("""{ "profiles": [ { "id": "a", "slots": 1, "premiumBuyRatioPercent": 45, "priceVariancePercent": 10, "restockMinutes": 30, "entries": [ { "item": "bread", "min": 1, "max": 1 } ] } ] }""")]
    [InlineData("""{ "profiles": [ { "id": "a", "slots": 1, "premiumItems": ["bread"], "priceVariancePercent": 10, "restockMinutes": 30, "entries": [ { "item": "bread", "min": 1, "max": 1 } ] } ] }""")]
    public void LoadFromJson_InvalidDocument_IsRejected(string json)
    {
        Action load = () => TraderCatalog.LoadFromJson(json, ShippedConfig.Items, ShippedConfig.Economy);
        load.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void Roll_SameEpoch_IsDeterministic_AndRestockChangesIt()
    {
        Catalog.TryGet("merchant", out TraderProfile profile);
        Span<TraderStockSlot> a = stackalloc TraderStockSlot[TraderCatalog.MaxSlots];
        Span<TraderStockSlot> b = stackalloc TraderStockSlot[TraderCatalog.MaxSlots];
        int na = TraderStockRoller.Roll(profile, s_stockKey, 77UL, 1000L, 0, a);
        int nb = TraderStockRoller.Roll(profile, s_stockKey, 77UL, 1000L, 0, b);
        na.Should().Be(profile.Slots);
        a[..na].SequenceEqual(b[..nb]).Should().BeTrue("the same (seed, trader, epoch) always rolls the same stock");

        int changed = 0;
        for (long epoch = 1001; epoch < 1021; epoch++)
        {
            int n = TraderStockRoller.Roll(profile, s_stockKey, 77UL, epoch, 0, b);
            changed += a[..na].SequenceEqual(b[..n]) ? 0 : 1;
        }

        changed.Should().BeGreaterThan(17, "restocks roll new stock");
        TraderStockRoller.Roll(profile, s_stockKey, 78UL, 1000L, 0, b);
        a[..na].SequenceEqual(b[..na]).Should().BeFalse("two villages stock differently");
    }

    [Fact]
    public void Roll_Slots_AreDistinctAndRespectStyleAndQuantityRanges()
    {
        Span<TraderStockSlot> slots = stackalloc TraderStockSlot[TraderCatalog.MaxSlots];
        foreach (TraderProfile profile in Catalog.Profiles)
        {
            for (byte style = 0; style < TraderCatalog.StyleNames.Count; style++)
            {
                for (long epoch = 0; epoch < 50; epoch++)
                {
                    int n = TraderStockRoller.Roll(profile, s_stockKey, (ulong)epoch * 31UL, epoch, style, slots);
                    n.Should().BeGreaterThan(0);
                    HashSet<uint> ids = [];
                    for (int i = 0; i < n; i++)
                    {
                        ids.Add(slots[i].ItemId).Should().BeTrue("an item is stocked in one slot only");
                        TraderStockEntry entry = Find(profile, slots[i].ItemId);
                        entry.AppliesTo(style).Should().BeTrue($"{profile.Id} only stocks style-appropriate goods");
                        slots[i].Quantity.Should().BeInRange(entry.MinQuantity, entry.MaxQuantity);
                        slots[i].PriceOffsetPercent.Should().BeInRange(
                            profile.PriceMarkupPercent - profile.PriceVariancePercent,
                            profile.PriceMarkupPercent + profile.PriceVariancePercent);
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(30)]
    [InlineData(80)]
    public void UnitPrice_StaysWithinVarianceAndAboveTheBuyBackPrice(int level)
    {
        foreach (TraderProfile profile in Catalog.Profiles)
        {
            foreach (TraderStockEntry entry in profile.Entries)
            {
                long list = Prices.GetListPrice(entry.ItemId, level);
                foreach (int offset in new[] { -profile.PriceVariancePercent, 0, profile.PriceVariancePercent })
                {
                    long price = TraderStockRoller.UnitPrice(Prices, new TraderStockSlot(entry.ItemId, 1, offset), level);
                    long maxSell = Prices.GetMaxSellPrice(entry.ItemId);
                    price.Should().BeGreaterThan(maxSell, "buy-then-sell never mints gold at any trader");
                    price.Should().BeGreaterThanOrEqualTo((long)Math.Floor(list * (100 - profile.PriceVariancePercent) / 100.0));
                    price.Should().BeLessThanOrEqualTo(Math.Max(maxSell + 1, (long)Math.Ceiling(list * (100 + profile.PriceVariancePercent) / 100.0)));
                }
            }
        }
    }

    [Fact]
    public void Clock_EpochAdvancesAtTheRestock_AndJitterDiffersPerTrader()
    {
        Catalog.TryGet("merchant", out TraderProfile profile);
        long epoch = TraderClock.EpochAt(5UL, profile, Now);
        int left = TraderClock.SecondsUntilRestock(5UL, profile, Now);
        left.Should().BeInRange(1, profile.RestockSeconds);
        TraderClock.EpochAt(5UL, profile, Now + left - 1).Should().Be(epoch);
        TraderClock.EpochAt(5UL, profile, Now + left).Should().Be(epoch + 1);
        TraderClock.SecondsUntilRestock(5UL, profile, Now + left).Should().Be(profile.RestockSeconds);

        HashSet<long> jitters = [];
        for (ulong key = 0; key < 20; key++)
        {
            long j = TraderClock.JitterOf(key, profile);
            j.Should().BeInRange(0, profile.RestockJitterSeconds);
            jitters.Add(j);
        }

        jitters.Count.Should().BeGreaterThan(10, "villages restock at different moments");
    }

    private static readonly TraderIdentity s_nobody = new(10UL, "nobody", 0);

    // One cart line at the price the trader shows now, confirmed for the epoch the buyer last saw.
    private static TradeBatchOutcome Buy(TraderBook book, TraderIdentity trader, long now, Wallet wallet, InventoryContainer bag, int slot, int quantity, long epoch)
    {
        Span<TraderOffer> offers = stackalloc TraderOffer[TraderCatalog.MaxSlots];
        int count = book.GetOffers(Catalog, Prices, trader, now, 10, offers, out _, out _);
        TraderOffer offer = slot < count ? offers[slot] : default;
        TradeLine[] cart = [new TradeLine(slot, offer.ItemId, quantity)];
        return book.TryBuyBatch(Catalog, Prices, trader, now, wallet, bag, cart, epoch, offer.UnitPrice * quantity, 10, 40);
    }

    [Fact]
    public void TryBuy_LimitedQuantity_SellsOutAndRestocksNextEpoch()
    {
        TraderBook book = new(s_stockKey);
        TraderIdentity trader = new(9UL, "general", 0);
        (TraderOffer offer, long epoch) = FirstOffer(book, trader, Now);
        Wallet wallet = RichWallet();
        InventoryContainer bag = new(48);

        Buy(book, trader, Now, wallet, bag, 0, offer.Remaining, epoch).Error.Should().Be(TradeBatchError.None);
        bag.CountItem(offer.ItemId).Should().Be(offer.Remaining);
        wallet.Gold.Should().Be(1_000_000L - (offer.UnitPrice * offer.Remaining));
        Buy(book, trader, Now, wallet, bag, 0, 1, epoch).Error.Should().Be(TradeBatchError.SoldOut);
        (TraderOffer after, _) = FirstOffer(book, trader, Now);
        after.Remaining.Should().Be(0);

        long later = Now + TraderClock.SecondsUntilRestock(trader.Key, Profile("general"), Now);
        Buy(book, trader, later, wallet, bag, 0, 1, epoch).Error.Should().Be(TradeBatchError.PricesChanged, "a restock changes what a click buys");
        Span<TraderOffer> fresh = stackalloc TraderOffer[TraderCatalog.MaxSlots];
        int n = book.GetOffers(Catalog, Prices, trader, later, 10, fresh, out long nextEpoch, out _);
        nextEpoch.Should().Be(epoch + 1);
        for (int i = 0; i < n; i++)
        {
            fresh[i].Remaining.Should().Be(fresh[i].Stocked, "the new epoch is fully stocked");
        }
    }

    [Fact]
    public void TryBuy_Failures_ChangeNothing()
    {
        TraderBook book = new(s_stockKey);
        TraderIdentity trader = new(10UL, "blacksmith", 2);
        (TraderOffer offer, long epoch) = FirstOffer(book, trader, Now);

        Wallet poor = new(1UL);
        InventoryContainer bag = new(48);
        Buy(book, trader, Now, poor, bag, 0, 1, epoch).Error.Should().Be(TradeBatchError.NotEnoughGold);
        bag.CountItem(offer.ItemId).Should().Be(0);

        Wallet rich = RichWallet();
        InventoryContainer full = new(48);
        for (int i = 0; i < 40; i++)
        {
            full.SetSlot(i, new ItemSlot(1U, 1));
        }

        Buy(book, trader, Now, rich, full, 0, 1, epoch).Error.Should().Be(TradeBatchError.BagFull);
        rich.Gold.Should().Be(1_000_000L, "a full bag is never charged");
        Buy(book, trader, Now, rich, bag, 99, 1, epoch).Error.Should().Be(TradeBatchError.InvalidRequest);
        Buy(book, trader, Now, rich, bag, 0, 0, epoch).Error.Should().Be(TradeBatchError.InvalidRequest);
        Buy(book, trader, Now, rich, bag, 0, 1, epoch - 1).Error.Should().Be(TradeBatchError.PricesChanged);
        Buy(book, s_nobody, Now, rich, bag, 0, 1, epoch).Error.Should().Be(TradeBatchError.InvalidRequest);
        rich.Gold.Should().Be(1_000_000L);
        FirstOffer(book, trader, Now).Offer.Remaining.Should().Be(offer.Remaining, "failed purchases sell nothing");
    }

    [Fact]
    public void Sales_DrainAndImport_RestoreRemainingStock()
    {
        TraderBook book = new(s_stockKey);
        TraderIdentity trader = new(11UL, "merchant", 1);
        InventoryContainer roomy = new(48);
        (TraderOffer offer, long epoch) = FirstOffer(book, trader, Now);
        Buy(book, trader, Now, RichWallet(), roomy, 0, 1, epoch).Error.Should().Be(TradeBatchError.None);

        List<TraderSalesRecord> drained = [];
        book.DrainDirty(drained);
        drained.Should().ContainSingle();
        List<TraderSalesRecord> again = [];
        book.DrainDirty(again);
        again.Should().BeEmpty("only changes are persisted");

        TraderBook restored = new(s_stockKey);
        restored.Import(drained[0]);
        FirstOffer(restored, trader, Now).Offer.Remaining.Should().Be(offer.Remaining - 1, "sales survive a restart");
    }

    [Fact]
    public void BuybackSpecialization_PricesAndBatchSell_EnforceAcceptsAndBuyRatio()
    {
        TraderProfile oreBroker = Profile("ore_broker");
        TraderProfile blacksmith = Profile("blacksmith");
        uint ironOre = ShippedConfig.Items.ResolveId("iron_ore");
        uint ironSword = ShippedConfig.Items.ResolveId("iron_sword");

        Prices.GetSellPrice(ironOre).Should().Be(3);
        Prices.GetSellPrice(ironOre, oreBroker).Should().Be(5);
        Prices.GetSellPrice(ironOre, blacksmith).Should().Be(0);
        Prices.GetSellPrice(ironSword, blacksmith).Should().Be(33);
        Prices.GetSellPrice(ironSword, oreBroker).Should().Be(0);

        VendorExchange vendor = new(Prices);
        Wallet wallet = new(1);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(ironOre, 5));
        bag.SetSlot(1, new ItemSlot(ironSword, 1));

        TradeBatchOutcome rejected = vendor.TrySellBatch(wallet, bag, [new(0, ironOre, 5), new(1, ironSword, 1)], PlayerInventoryLayout.BagLimit, 25, trader: oreBroker);
        rejected.Error.Should().Be(TradeBatchError.NotSellable);
        rejected.Line.Should().Be(1);
        wallet.Gold.Should().Be(0);
        bag.GetSlot(0).Quantity.Should().Be(5);

        TradeBatchOutcome accepted = vendor.TrySellBatch(wallet, bag, [new(0, ironOre, 5)], PlayerInventoryLayout.BagLimit, 25, trader: oreBroker);
        accepted.IsOk.Should().BeTrue();
        wallet.Gold.Should().Be(25);
        bag.GetSlot(0).IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void AcceptsItem_DefaultEmptyAcceptSets_AcceptsNonExcludedItems()
    {
        TraderCatalog fallback = TraderCatalog.LoadFromJson(
            """{ "profiles": [ { "id": "custom", "slots": 1, "priceVariancePercent": 10, "restockMinutes": 30, "excludeItems": ["bread"], "entries": [ { "item": "bread", "min": 1, "max": 1 } ] } ] }""",
            ShippedConfig.Items,
            ShippedConfig.Economy);
        fallback.TryGet("custom", out TraderProfile profile).Should().BeTrue();
        profile.BuyRatioPercent.Should().Be(ShippedConfig.Economy.Vendor.SellRatioPercent);

        ShippedConfig.Items.TryGetByCode("bread", out ItemCatalogEntry? bread).Should().BeTrue();
        ShippedConfig.Items.TryGetByCode("iron_ore", out ItemCatalogEntry? ironOre).Should().BeTrue();
        profile.AcceptsItem(bread!).Should().BeFalse();
        profile.AcceptsItem(ironOre!).Should().BeTrue();
    }

    private static Wallet RichWallet()
    {
        Wallet wallet = new(1UL);
        wallet.TryCredit(CurrencyKind.Gold, 1_000_000L, CurrencyReason.VendorSale).IsOk.Should().BeTrue();
        return wallet;
    }

    private static TraderProfile Profile(string id)
    {
        Catalog.TryGet(id, out TraderProfile profile).Should().BeTrue();
        return profile;
    }

    private static (TraderOffer Offer, long Epoch) FirstOffer(TraderBook book, in TraderIdentity trader, long now)
    {
        Span<TraderOffer> offers = stackalloc TraderOffer[TraderCatalog.MaxSlots];
        int n = book.GetOffers(Catalog, Prices, trader, now, 10, offers, out long epoch, out _);
        n.Should().BeGreaterThan(0);
        return (offers[0], epoch);
    }

    private static TraderStockEntry Find(TraderProfile profile, uint itemId)
    {
        foreach (TraderStockEntry e in profile.Entries)
        {
            if (e.ItemId == itemId)
            {
                return e;
            }
        }

        throw new InvalidOperationException("item not in profile");
    }
}
