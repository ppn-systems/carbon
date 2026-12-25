// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Menu;

/// <summary>The lines under the title, and the one this app launch shows.</summary>
internal sealed class TitleSplash
{
    private static readonly string[] s_keys =
    [
        "login.splash.explore",
        "login.splash.solo_or_coop",
        "login.splash.blood_moon",
        "login.splash.skyhaven",
        "login.splash.forge_enchant",
        "login.splash.shelter_dusk",
        "login.splash.double_chest",
        "login.splash.attribute_points",
        "login.splash.mods_welcome",
        "login.splash.campfire_night",
        "login.splash.smelt_legends",
        "login.splash.jump_cliffs",
        "login.splash.hunger_rest",
        "login.splash.frontier_bosses",
        "login.splash.wilds",
        "login.splash.craft_story",
    ];

    /// <param name="roll">Any number; it picks one of <see cref="Keys"/>, going round at both ends.</param>
    public TitleSplash(int roll) => this.Index = ((roll % s_keys.Length) + s_keys.Length) % s_keys.Length;

    /// <summary>Gets the locale keys of all the lines.</summary>
    public static IReadOnlyList<string> Keys => s_keys;

    /// <summary>Gets the index of the line rolled for this app launch.</summary>
    public int Index { get; }

    /// <summary>The line in the player's language; the plain subtitle when a language has no such line.</summary>
    public string Resolve() =>
        GameText.Current.TryGet(s_keys[this.Index], out string splash) ? splash : GameText.Get("login.subtitle");
}
