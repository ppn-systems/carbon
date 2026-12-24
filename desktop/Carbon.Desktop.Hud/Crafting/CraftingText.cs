// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// Localized, per-frame-cached labels of the crafting window (<c>craft.*</c> keys, ADR-023). Each visible recipe row
/// owns its own <see cref="CachedText"/>, so redrawing an unchanged list allocates nothing.
/// </summary>
internal sealed class CraftingText
{
    private readonly CachedText[] _rowNames;
    private readonly CachedText[] _rowTags;
    private readonly CachedText _title = new();
    private readonly CachedText _owned = new();
    private readonly CachedText _station = new();
    private readonly CachedText _fee = new();
    private readonly CachedText _reason = new();
    private readonly CachedText[] _ingredientCounts;
    private int _lastMatched = -1;
    private int _lastTotal = -1;
    private string _matchBadge = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="CraftingText"/> class.</summary>
    /// <param name="visibleRows">Recipe rows shown at once.</param>
    /// <param name="maxIngredients">Ingredient cards shown at once.</param>
    public CraftingText(int visibleRows, int maxIngredients)
    {
        _rowNames = CachedText.CreateArray(visibleRows);
        _rowTags = CachedText.CreateArray(visibleRows);
        _ingredientCounts = CachedText.CreateArray(maxIngredients);
    }

    /// <summary>Formats the matched recipe count badge (<c>12/36</c>) without per-frame allocations.</summary>
    public string MatchBadge(int matched, int total)
    {
        if (matched != _lastMatched || total != _lastTotal)
        {
            _lastMatched = matched;
            _lastTotal = total;
            _matchBadge = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{matched}/{total}");
        }

        return _matchBadge;
    }

    /// <summary>Filter tab label keys, in tab order.</summary>
    public static string[] TabKeys { get; } = ["craft.tab.all", "craft.tab.weapons", "craft.tab.armor", "craft.tab.tools", "craft.tab.build", "craft.tab.potions"];

    /// <summary><c>Iron Sword x1</c> for a recipe row.</summary>
    public string RowName(int row, string itemName, int quantity) =>
        _rowNames[row].Format("craft.output", new TextArg("item", itemName), new TextArg("count", quantity));

    /// <summary><c>Iron Sword x1</c> for the selected recipe header.</summary>
    public string Title(string itemName, int quantity) =>
        _title.Format("craft.output", new TextArg("item", itemName), new TextArg("count", quantity));

    /// <summary>Label key of a station.</summary>
    public static string StationKey(CraftingStation station) => station switch
    {
        CraftingStation.None => "craft.station.hand",
        CraftingStation.Workbench => "craft.station.workbench",
        CraftingStation.Forge => "craft.station.forge",
        CraftingStation.Stove => "craft.station.stove",
        CraftingStation.Alchemy => "craft.station.shrine",
        CraftingStation.Furnace => "craft.station.furnace",
        _ => "craft.station.generic",
    };

    /// <summary><c>Owned: 2</c>.</summary>
    public string Owned(int owned) => _owned.Format("craft.owned", new TextArg("owned", owned));

    /// <summary><c>Forge: out of reach</c>; a hand recipe says only that.</summary>
    public string Station(CraftingStation station, bool inReach) =>
        station == CraftingStation.None
            ? GameText.Get(StationKey(station))
            : _station.Format(inReach ? "craft.station.in_reach" : "craft.station.out_of_reach", new TextArg("station", GameText.Get(StationKey(station))));

    /// <summary><c>Fee 120 gold</c>.</summary>
    public string Fee(long gold) => _fee.Format("craft.fee", new TextArg("gold", gold));

    /// <summary>Why the recipe cannot be crafted; empty when it can.</summary>
    public string Reason(CraftBlock block, CraftingStation station) => block switch
    {
        CraftBlock.Station => _reason.Format("craft.blocked.station", new TextArg("station", GameText.Get(StationKey(station)))),
        CraftBlock.Materials => GameText.Get("craft.blocked.materials"),
        CraftBlock.Gold => GameText.Get("craft.blocked.gold"),
        CraftBlock.Room => GameText.Get("craft.blocked.room"),
        CraftBlock.None or _ => string.Empty,
    };

    /// <summary>Short category tag under a recipe row (<c>Weapon  34 DMG</c>).</summary>
    public string ShortTag(int row, ItemRules rules, uint itemId)
    {
        if (!rules.Items.TryGet(itemId, out ItemArchetype? def))
        {
            return string.Empty;
        }

        CachedText cache = _rowTags[row];
        return def.Category switch
        {
            ItemCategory.Weapon => cache.Format("craft.tag.weapon", new TextArg("dmg", (int)def.BaseDamage)),
            ItemCategory.Armor => cache.Format("craft.tag.armor", new TextArg("def", (int)def.ArmorDefense)),
            ItemCategory.Tool => cache.Format("craft.tag.tool", new TextArg("tier", def.HarvestTier)),
            ItemCategory.Placeable => GameText.Get("craft.tag.structure"),
            ItemCategory.Consumable => GameText.Get("craft.tag.consumable"),
            ItemCategory.Accessory => GameText.Get("craft.tag.accessory"),
            ItemCategory.Quest => GameText.Get("craft.tag.quest"),
            ItemCategory.Resource or ItemCategory.None or _ => GameText.Get("craft.tag.material"),
        };
    }

    /// <summary><c>2 + 40/5</c> for an ingredient card when nearby chests hold the item too (cached per card).</summary>
    public string IngredientCount(int index, int have, int stored, int need)
    {
        if (stored <= 0)
        {
            return this.IngredientCount(index, have, need);
        }

        return index < _ingredientCounts.Length
            ? _ingredientCounts[index].Format("craft.ingredient_count_storage", new TextArg("have", have), new TextArg("stored", stored), new TextArg("need", need))
            : GameText.Format("craft.ingredient_count_storage", new TextArg("have", have), new TextArg("stored", stored), new TextArg("need", need));
    }

    /// <summary><c>2/5</c> for an ingredient card (cached per card).</summary>
    public string IngredientCount(int index, int have, int need) =>
        index < _ingredientCounts.Length
            ? _ingredientCounts[index].Format("craft.ingredient_count", new TextArg("have", have), new TextArg("need", need))
            : GameText.Format("craft.ingredient_count", new TextArg("have", have), new TextArg("need", need));
}
