// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;

namespace Carbon.Desktop.Abstractions.Localization;

/// <summary>
/// What a village is called in the language of the client (ADR-152): the line of <c>[village_name]</c> that its land and its
/// <see cref="VillageNaming.Number"/> choose. The keys are built once, so asking again makes no new string.
/// </summary>
public static class VillageNames
{
    private static readonly string[][] s_keys = BuildKeys();

    /// <summary>Gets the name of the village of a kind whose centre is on a world tile.</summary>
    /// <param name="seed">World seed.</param>
    /// <param name="kind">What kind of village it is.</param>
    /// <param name="centreTileX">World tile X of the centre.</param>
    /// <param name="centreTileY">World tile Y of the centre.</param>
    public static string Of(ulong seed, PointOfInterestKind kind, int centreTileX, int centreTileY) =>
        GameText.Get(Key(VillageStyles.Of(kind), VillageNaming.Number(seed, centreTileX, centreTileY)));

    /// <summary>Gets the locale key of a name (<c>village_name.temperate_07</c>).</summary>
    /// <param name="style">The land the village stands in.</param>
    /// <param name="number">0 to <see cref="VillageNaming.Count"/> less one.</param>
    public static string Key(VillageStyle style, int number) => s_keys[(int)style][number];

    private static string[][] BuildKeys()
    {
        VillageStyle[] styles = Enum.GetValues<VillageStyle>();
        string[][] keys = new string[styles.Length][];
        foreach (VillageStyle style in styles)
        {
            string land = GameText.ToSnakeCase(style.ToString());
            string[] row = new string[VillageNaming.Count];
            for (int i = 0; i < row.Length; i++)
            {
                // Two digits of the key, not a number a player reads.
                row[i] = "village_name." + land + "_" + (char)('0' + (i / 10)) + (char)('0' + (i % 10));
            }

            keys[(int)style] = row;
        }

        return keys;
    }
}
