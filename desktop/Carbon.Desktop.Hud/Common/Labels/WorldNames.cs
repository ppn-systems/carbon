// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Hud.Common.Labels;

/// <summary>The localized name of a world, by its id.</summary>
internal static class WorldNames
{
    /// <summary>Gets the name of <paramref name="worldId"/>, or "elsewhere" for one without a name of its own.</summary>
    public static string Get(string worldId) => GameText.Get(worldId switch
    {
        "skyhaven" => "party.world.skyhaven",
        "overworld" => "party.world.overworld",
        "caverns" => "party.world.caverns",
        "tower" => "party.world.tower",
        "warfield" => "party.world.warfield",
        "rift" => "party.world.rift",
        _ => "party.world.elsewhere",
    });
}
