// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Carbon.Contracts.Items.Inventory;
using Carbon.Economy.Config;
using Carbon.Economy.Loot;
using Carbon.Economy.Vendor;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Smelting;
using Carbon.Maps.Props;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>
/// Expected hours of play to obtain a gear kit (the best armour piece per slot plus the best weapon of a tier), derived
/// from the shipped configs: <c>loot.json</c> drop rates, <c>economy.json</c> kills per hour and gold per kill,
/// <c>recipes.json</c> quantities, crafting fees and smelting time, and <c>spawning.json</c> elite and boss frequency.
/// </summary>
/// <remarks>
/// Model (documented in <c>docs/gameplay/economy.md</c>):
/// <list type="bullet">
/// <item>The player farms a tier's kit at the middle level of its band (tier 4: 35..54 → 44). Every monster table whose
/// minimum level is at most 3 above that is reachable, and the player farms each one at the best level up to that middle
/// level, so a stockpiled low-level material carries no gray-mob penalty.</item>
/// <item>Normal monsters die at <c>designTargets.killsPerHour</c>, elites at that times <c>dayEliteChance</c>, bosses once
/// per two lair respawns. Veins give the ore of their <c>props.json</c> harvest entry at the vein rates below.</item>
/// <item>Each material comes from its fastest route: a drop, a recipe, or vendor gold. All materials from one source
/// drop together, so a source costs the hours of its slowest material. Gold (fees, vendor buys, fuel) costs hours only
/// beyond the net gold earned while farming. Furnace time counts in full.</item>
/// </list>
/// </remarks>
internal sealed class GearGrindModel
{
    /// <summary>Tier → required level (docs/gameplay/progression.md), with the level after the cap closing tier 6.</summary>
    public static readonly int[] TierLevels = [1, 8, 20, 35, 55, 75, 100];

    /// <summary>Hours of play per tier kit the owner targets: tiers 1–2, 3–4 and 5–6.</summary>
    public static readonly (double Min, double Max)[] GrindTargets = [(3, 6), (3, 6), (15, 30), (15, 30), (50, 100), (50, 100)];

    private const int ReachLevels = 3;
    private const double WorldTicksPerSecond = 30d;
    private const double BossKillsPerLairRespawn = 0.5;
    private const string RareVeinOre = "starfall_ore";

    /// <summary>Veins a player mines per hour. Starfall veins only spawn 2500+ tiles out and rarely.</summary>
    private static readonly (MapPropKind Vein, double VeinsPerHour)[] s_veins =
    [
        (MapPropKind.CopperVein, 30), (MapPropKind.IronVein, 24), (MapPropKind.SilverVein, 16), (MapPropKind.GoldVein, 12),
        (MapPropKind.EmberiteVein, 8), (MapPropKind.StarfallVein, 2),
    ];

    private readonly ItemCatalog _items;
    private readonly RecipeCatalog _recipes;
    private readonly PriceBook _prices;
    private readonly Dictionary<string, Dictionary<uint, double>> _rates = [];
    private readonly Dictionary<string, SourceKind> _kinds = [];
    private readonly Dictionary<string, double> _minChance = [];
    private readonly Dictionary<uint, Route> _routes = [];
    private readonly double _fuelGoldPerUnit;

    public GearGrindModel(int tier)
    {
        this.Tier = tier;
        this.FarmLevel = (TierLevels[tier - 1] + TierLevels[tier] - 1) / 2;
        _items = ShippedConfig.Items;
        _recipes = ShippedConfig.Recipes;
        _prices = new PriceBook(_items, ShippedConfig.Economy, ShippedConfig.CraftingFees);
        EconomyConfig economy = ShippedConfig.Economy;

        using JsonDocument spawning = JsonDocument.Parse(ShippedConfig.Read("spawning.json"));
        double killsPerHour = economy.DesignTargets.KillsPerHour;
        double eliteKillsPerHour = killsPerHour * spawning.RootElement.GetProperty("dayEliteChance").GetDouble();
        double lairRespawnSeconds = spawning.RootElement.GetProperty("bossLairs").GetProperty("respawnTicks").GetDouble() / WorldTicksPerSecond;
        double bossKillsPerHour = 3600d / lairRespawnSeconds * BossKillsPerLairRespawn;

        double goldPerKillSum = 0d;
        int goldTables = 0;
        foreach (LootTable table in ShippedConfig.Loot.All)
        {
            if (table.Kind != LootSourceKind.Monster || table.MinLevel > this.FarmLevel + ReachLevels)
            {
                continue;
            }

            int monsterLevel = Math.Clamp(this.FarmLevel, table.MinLevel, table.MaxLevel);
            int playerLevel = Math.Max(1, Math.Min(this.FarmLevel, table.MaxLevel));
            double kills = table.IsBoss ? bossKillsPerHour : table.IsElite ? eliteKillsPerHour : killsPerHour;
            if (!table.IsBoss && !table.IsElite)
            {
                goldPerKillSum += table.ExpectedGoldPerKill(new LootContext(monsterLevel));
                goldTables++;
            }

            LootContext context = new(monsterLevel, playerLevel, table.IsElite, table.IsBoss);
            double keep = table.ItemDropKeepPercent(in context) / 100d;
            Dictionary<uint, double> rates = [];
            foreach (LootEntry entry in table.Guaranteed)
            {
                if (entry.AllowsLevel(monsterLevel))
                {
                    rates[entry.ItemId] = rates.GetValueOrDefault(entry.ItemId) + ((entry.Min + entry.Max) / 2d * keep * kills);
                }
            }

            int totalWeight = table.NothingWeight;
            foreach (LootEntry entry in table.Weighted)
            {
                totalWeight += entry.AllowsLevel(monsterLevel) ? entry.Weight : 0;
            }

            int rolls = table.Rolls + (table.IsBoss ? table.BossExtraRolls : table.IsElite ? table.EliteExtraRolls : 0);
            foreach (LootEntry entry in table.Weighted)
            {
                if (!entry.AllowsLevel(monsterLevel))
                {
                    continue;
                }

                double chance = (double)entry.Weight / totalWeight;
                rates[entry.ItemId] = rates.GetValueOrDefault(entry.ItemId) + (rolls * chance * (entry.Min + entry.Max) / 2d * keep * kills);
                string key = Key(table.Id, entry.ItemId);
                _minChance[key] = Math.Min(_minChance.GetValueOrDefault(key, 1d), chance);
            }

            _rates[table.Id] = rates;
            _kinds[table.Id] = table.IsBoss ? SourceKind.Boss : table.IsElite ? SourceKind.Elite : SourceKind.Normal;
        }

        PropHarvestTable harvest = PropHarvestTable.LoadFromJson(ShippedConfig.Read("props.json"));
        foreach ((MapPropKind vein, double veinsPerHour) in s_veins)
        {
            Assert.True(harvest.TryGet(vein, out PropHarvestRule rule), $"props.json has no harvest entry for {vein}.");
            string source = "vein:" + rule.ItemCode;
            _rates[source] = new Dictionary<uint, double> { [_items.ResolveId(rule.ItemCode)] = veinsPerHour * rule.Quantity };
            _kinds[source] = rule.ItemCode == RareVeinOre ? SourceKind.RareVein : SourceKind.Vein;
        }

        double sinkShare = economy.DesignTargets.SinkShare.FirstOrDefault(r => r.MinLevel <= this.FarmLevel && this.FarmLevel <= r.MaxLevel) is { } band
            ? (band.Min + band.Max) / 2d
            : 0.5d;
        this.NetGoldPerHour = killsPerHour * (goldPerKillSum / goldTables) * (1d - sinkShare);

        _fuelGoldPerUnit = double.MaxValue;
        foreach (KeyValuePair<uint, ushort> fuel in _recipes.Smelting.Fuels)
        {
            long price = _prices.GetBuyPrice(fuel.Key);
            if (price > 0)
            {
                _fuelGoldPerUnit = Math.Min(_fuelGoldPerUnit, (double)price / fuel.Value);
            }
        }
    }

    private enum SourceKind
    {
        Normal,
        Elite,
        Boss,
        Vein,
        RareVein,
    }

    public int Tier { get; }

    public int FarmLevel { get; }

    public double NetGoldPerHour { get; }

    /// <summary>Gets the kit of a tier: the best armour piece per slot (stat budget) and the hardest-hitting weapon.</summary>
    /// <param name="tier">Gear tier.</param>
    /// <returns>Item ids of the kit.</returns>
    public static IReadOnlyList<ItemCatalogEntry> Kit(int tier)
    {
        List<ItemCatalogEntry> kit = [];
        ItemCatalogEntry[] all = ShippedConfig.Items.All.ToArray();
        foreach (EquipmentSlotKind slot in new[] { EquipmentSlotKind.Head, EquipmentSlotKind.Chest, EquipmentSlotKind.Legs, EquipmentSlotKind.Feet })
        {
            kit.Add(all.Where(i => i.Category == ItemCategory.Armor && i.Tier == tier && i.EquipSlot == slot)
                .OrderByDescending(StatBudget).ThenByDescending(i => i.BasePrice).First());
        }

        kit.Add(all.Where(i => i.Category == ItemCategory.Weapon && i.Tier == tier)
            .OrderByDescending(i => i.BaseDamage).ThenByDescending(i => i.BasePrice).First());
        return kit;
    }

    /// <summary>Stat budget of an armour piece or accessory: DEF counts double, HP and MP half.</summary>
    /// <param name="item">Item.</param>
    /// <returns>Budget.</returns>
    public static double StatBudget(ItemCatalogEntry item) => (2d * item.ArmorDefense) + (0.5d * (item.BonusHealth + item.BonusMana));

    /// <summary>Computes the hours to obtain <paramref name="items"/> (one of each).</summary>
    /// <param name="items">Items to obtain.</param>
    /// <returns>The hour breakdown.</returns>
    public GrindCost Hours(IEnumerable<ItemCatalogEntry> items)
    {
        Dictionary<string, double> drops = [];
        Totals totals = new();
        foreach (ItemCatalogEntry item in items)
        {
            this.Expand(item.Id, 1, drops, totals);
        }

        Dictionary<string, double> perSource = [];
        foreach ((string key, double quantity) in drops)
        {
            (string source, uint itemId) = Split(key);
            perSource[source] = Math.Max(perSource.GetValueOrDefault(source), quantity / _rates[source][itemId]);
        }

        double killHours = perSource.Where(p => _kinds[p.Key] is not (SourceKind.Vein or SourceKind.RareVein)).Sum(p => p.Value);
        double goldHours = Math.Max(0d, totals.Gold - (killHours * this.NetGoldPerHour)) / this.NetGoldPerHour;
        double smeltHours = totals.SmeltSeconds / 3600d;
        bool needsRare = drops.Keys.Any(this.IsRare);
        return new GrindCost(perSource.Values.Sum() + goldHours + smeltHours, perSource, totals.Gold, goldHours, smeltHours, needsRare);
    }

    private static string Key(string source, uint itemId) => source + "|" + itemId.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static (string Source, uint ItemId) Split(string key)
    {
        int bar = key.LastIndexOf('|');
        return (key[..bar], uint.Parse(key[(bar + 1)..], System.Globalization.CultureInfo.InvariantCulture));
    }

    // A rare drop: an elite, boss or rare-vein source, or a weighted roll of at most 5 %.
    private bool IsRare(string key) =>
        _kinds[Split(key).Source] is SourceKind.Elite or SourceKind.Boss or SourceKind.RareVein || _minChance.GetValueOrDefault(key, 1d) <= 0.05d;

    private void Expand(uint itemId, double quantity, Dictionary<string, double> drops, Totals totals)
    {
        Route route = this.RouteOf(itemId, []);
        switch (route.Kind)
        {
            case RouteKind.Drop:
                string key = Key(route.Source!, itemId);
                drops[key] = drops.GetValueOrDefault(key) + quantity;
                break;
            case RouteKind.Buy:
                totals.Gold += _prices.GetBuyPrice(itemId) * quantity;
                break;
            case RouteKind.Craft:
                CraftingRecipe recipe = route.Recipe!;
                double crafts = Math.Ceiling(quantity / recipe.Output.Quantity);
                (double fee, double seconds, double fuelGold) = this.CraftCost(recipe);
                totals.Gold += (fee + fuelGold) * crafts;
                totals.SmeltSeconds += seconds * crafts;
                foreach (RecipeIngredient ingredient in recipe.Ingredients)
                {
                    this.Expand(ingredient.ItemId, ingredient.Quantity * crafts, drops, totals);
                }

                break;
            case RouteKind.None:
            default:
                throw new InvalidOperationException($"'{this.Code(itemId)}' cannot be obtained by a tier {this.Tier} player (level {this.FarmLevel}).");
        }
    }

    private Route RouteOf(uint itemId, HashSet<uint> visiting)
    {
        if (_routes.TryGetValue(itemId, out Route cached))
        {
            return cached;
        }

        Route best = new(RouteKind.None, double.PositiveInfinity, null, null);
        foreach ((string source, Dictionary<uint, double> rates) in _rates)
        {
            if (rates.TryGetValue(itemId, out double perHour) && perHour > 0d && 1d / perHour < best.UnitHours)
            {
                best = new Route(RouteKind.Drop, 1d / perHour, source, null);
            }
        }

        if (visiting.Add(itemId))
        {
            foreach (CraftingRecipe recipe in _recipes.All)
            {
                if (recipe.Output.ItemId != itemId)
                {
                    continue;
                }

                (double fee, double seconds, double fuelGold) = this.CraftCost(recipe);
                double hours = ((fee + fuelGold) / this.NetGoldPerHour) + (seconds / 3600d);
                foreach (RecipeIngredient ingredient in recipe.Ingredients)
                {
                    hours += ingredient.Quantity * this.RouteOf(ingredient.ItemId, visiting).UnitHours;
                }

                hours /= recipe.Output.Quantity;
                if (hours < best.UnitHours)
                {
                    best = new Route(RouteKind.Craft, hours, null, recipe);
                }
            }

            visiting.Remove(itemId);
        }

        long buy = _prices.GetBuyPrice(itemId);
        if (buy > 0 && buy / this.NetGoldPerHour < best.UnitHours)
        {
            best = new Route(RouteKind.Buy, buy / this.NetGoldPerHour, null, null);
        }

        if (visiting.Count == 0)
        {
            _routes[itemId] = best;
        }

        return best;
    }

    // Station fee in gold, furnace seconds and furnace fuel gold of one craft. The furnace burns fuel instead of a fee.
    private (double Fee, double Seconds, double FuelGold) CraftCost(CraftingRecipe recipe)
    {
        if (recipe.Station != CraftingStation.Furnace)
        {
            return (_prices.GetCraftingFee(recipe), 0d, 0d);
        }

        SmeltingRecipe smelt = _recipes.Smelting.TryGetByInput(recipe.Ingredients[0].ItemId, out SmeltingRecipe found)
            ? found
            : throw new InvalidOperationException($"furnace recipe '{recipe.Code}' has no smelting entry");
        return (0d, smelt.SmeltSeconds, smelt.FuelSmelts * _fuelGoldPerUnit);
    }

    private string Code(uint itemId) => _items.TryGet(itemId, out ItemCatalogEntry? item) ? item.Code : itemId.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private enum RouteKind
    {
        None,
        Drop,
        Buy,
        Craft,
    }

    private readonly record struct Route(RouteKind Kind, double UnitHours, string? Source, CraftingRecipe? Recipe);

    private sealed class Totals
    {
        public double Gold { get; set; }

        public double SmeltSeconds { get; set; }
    }
}

/// <summary>Hours to obtain a set of items.</summary>
/// <param name="TotalHours">Farming + gold + furnace hours.</param>
/// <param name="HoursBySource">Farming hours per loot source or vein.</param>
/// <param name="Gold">Gold spent on fees, vendor buys and fuel.</param>
/// <param name="GoldHours">Hours of net gold income beyond what farming earned.</param>
/// <param name="SmeltHours">Furnace hours.</param>
/// <param name="NeedsRareDrop">Whether a material comes from an elite, a boss, a rare vein or a roll of at most 5 %.</param>
internal sealed record GrindCost(
    double TotalHours,
    IReadOnlyDictionary<string, double> HoursBySource,
    double Gold,
    double GoldHours,
    double SmeltHours,
    bool NeedsRareDrop);
