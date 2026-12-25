// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The crafting window's formatted strings, each rebuilt only when its arguments or the language change.</summary>
internal sealed class CraftingText
{
    private readonly CachedText _title = new();
    private readonly CachedText _owned = new();
    private readonly CachedText _station = new();
    private readonly CachedText _reason = new();
    private readonly CachedText _count = new();
    private readonly CachedText[] _ingredientCounts;

    public CraftingText(int maxIngredients = CraftingModalLayout.MaxIngredientRows) => _ingredientCounts = CachedText.CreateArray(maxIngredients);

    public static string[] TabKeys { get; } = ["craft.tab.all", "craft.tab.weapons", "craft.tab.armor", "craft.tab.tools", "craft.tab.build", "craft.tab.potions"];

    public string Count(int shown, int total) => _count.Format("craft.count", new TextArg("shown", shown), new TextArg("total", total));

    public string Title(string itemName, int quantity) =>
        _title.Format("craft.output", new TextArg("item", itemName), new TextArg("count", quantity));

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

    public string Owned(int owned) => _owned.Format("craft.owned", new TextArg("owned", owned));

    public string Station(CraftingStation station, bool inReach) =>
        station == CraftingStation.None
            ? GameText.Get(StationKey(station))
            : _station.Format(inReach ? "craft.station.in_reach" : "craft.station.out_of_reach", new TextArg("station", GameText.Get(StationKey(station))));

    public string Reason(CraftBlock block, CraftingStation station) => block switch
    {
        CraftBlock.Station => _reason.Format("craft.blocked.station", new TextArg("station", GameText.Get(StationKey(station)))),
        CraftBlock.Materials => GameText.Get("craft.blocked.materials"),
        CraftBlock.Gold => GameText.Get("craft.blocked.gold"),
        CraftBlock.Room => GameText.Get("craft.blocked.room"),
        CraftBlock.None or _ => string.Empty,
    };

    public string IngredientCount(int index, int have, int stored, int need) =>
        stored <= 0
            ? _ingredientCounts[index].Format("craft.ingredient_count", new TextArg("have", have), new TextArg("need", need))
            : _ingredientCounts[index].Format("craft.ingredient_count_storage", new TextArg("have", have), new TextArg("stored", stored), new TextArg("need", need));
}
