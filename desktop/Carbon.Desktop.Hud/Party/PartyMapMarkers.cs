// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Party;

/// <summary>The diamond that marks a party member on both maps: a shape of its own, not only a colour.</summary>
internal static class PartyMapMarkers
{
    /// <summary>Gets whether member <paramref name="index"/> has a place on the local player's map.</summary>
    public static bool IsOnMap(PartyView party, int index)
    {
        ArgumentNullException.ThrowIfNull(party);
        PartyMemberView member = party.Members[index];
        return index != party.SelfIndex && member.Online && member.WorldId.Length > 0 &&
            string.Equals(member.WorldId, party.Self.WorldId, StringComparison.Ordinal);
    }

    /// <summary>Draws one marker centred on <paramref name="at"/>.</summary>
    public static void Draw(GeometryBatch batch, Vector2 at, float size)
    {
        DrawDiamond(batch, at, size + 2f, UiPalette.TextOutline);
        DrawDiamond(batch, at, size, new ColorRgba(56, 220, 210, 255));
    }

    private static void DrawDiamond(GeometryBatch batch, Vector2 at, float size, ColorRgba color)
    {
        Vector2 top = at with { Y = at.Y - size };
        Vector2 bottom = at with { Y = at.Y + size };
        batch.FillTriangle(top, at with { X = at.X + size }, bottom, color);
        batch.FillTriangle(top, bottom, at with { X = at.X - size }, color);
    }
}
