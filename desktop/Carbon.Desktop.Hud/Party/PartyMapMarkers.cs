// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Party;

/// <summary>The head and shoulders that mark a party member on both maps: a shape of its own, not only a colour.</summary>
internal static class PartyMapMarkers
{
    /// <summary>The colour of a member's name.</summary>
    public static readonly ColorRgba Color = new(96, 232, 222, 255);

    private static readonly CellColors s_colors = new(new ColorRgba(176, 248, 240, 255), Color, new ColorRgba(30, 150, 156, 255));

    private static readonly string[] s_shape =
    [
        "..OOOO..",
        ".OLLBBO.",
        ".OLBBSO.",
        "..OOOO..",
        ".OOOOOO.",
        "OLLBBBSO",
        "OLBBBSSO",
        "OOOOOOOO",
    ];

    /// <summary>Gets whether member <paramref name="index"/> has a place on the local player's map.</summary>
    public static bool IsOnMap(PartyView party, int index)
    {
        ArgumentNullException.ThrowIfNull(party);
        PartyMemberView member = party.Members[index];
        return index != party.SelfIndex && member.Online && member.WorldId.Length > 0 &&
            string.Equals(member.WorldId, party.Self.WorldId, StringComparison.Ordinal);
    }

    /// <summary>Draws one marker centred on <paramref name="at"/>; <paramref name="cell"/> is the size of a cell.</summary>
    public static void Draw(GeometryBatch batch, Vector2 at, float cell = 2f) => CellArt.Draw(batch, s_shape, at, cell, in s_colors);
}
