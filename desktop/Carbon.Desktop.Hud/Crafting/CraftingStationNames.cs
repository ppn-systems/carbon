// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The one place a crafting station is named, for the crafting window, the tracker and the codex.</summary>
internal static class CraftingStationNames
{
    /// <summary>Gets the locale key naming <paramref name="station"/>.</summary>
    public static string Key(CraftingStation station) => station switch
    {
        CraftingStation.None => "craft.station.hand",
        CraftingStation.Workbench => "craft.station.workbench",
        CraftingStation.Forge => "craft.station.forge",
        CraftingStation.Stove => "craft.station.stove",
        CraftingStation.Alchemy => "craft.station.alchemy",
        CraftingStation.Furnace => "craft.station.furnace",
        _ => "craft.station.generic",
    };
}
