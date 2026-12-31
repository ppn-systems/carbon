// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Hud.Activities.Festivals;

/// <summary>The player's name for a season code the server sends.</summary>
internal static class SeasonNames
{
    public static string Of(string code) => code switch
    {
        "tet" => GameText.Get("season.name.tet"),
        "hung_kings" => GameText.Get("season.name.hung_kings"),
        "mid_autumn" => GameText.Get("season.name.mid_autumn"),
        "halloween" => GameText.Get("season.name.halloween"),
        "christmas" => GameText.Get("season.name.christmas"),
        "auto" => GameText.Get("season.name.auto"),
        "off" => GameText.Get("season.name.off"),
        "none" => GameText.Get("season.name.none"),
        _ => code,
    };
}
