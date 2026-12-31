// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Social.Parties;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Social.Party;

/// <summary>The marks of party pings on the maps: each kind has a shape of its own, not only a colour (ADR-122 D5).</summary>
internal static class PartyPingMarkers
{
    private static readonly ColorRgba s_go = new(74, 222, 128, 255);
    private static readonly ColorRgba s_danger = new(248, 82, 82, 255);
    private static readonly ColorRgba s_loot = new(250, 204, 21, 255);

    /// <summary>Gets the colour of <paramref name="kind"/>.</summary>
    public static ColorRgba ColorOf(PartyPingKind kind) => kind switch
    {
        PartyPingKind.Danger => s_danger,
        PartyPingKind.Loot => s_loot,
        PartyPingKind.Go or PartyPingKind.None or _ => s_go,
    };

    /// <summary>Draws the mark of <paramref name="kind"/> centred on <paramref name="at"/>: a ring, a triangle or a square.</summary>
    public static void Draw(GeometryBatch batch, Vector2 at, float size, PartyPingKind kind)
    {
        ColorRgba color = ColorOf(kind);
        switch (kind)
        {
            case PartyPingKind.Danger:
                Triangle(batch, at, size + 2f, UiPalette.TextOutline);
                Triangle(batch, at, size, color);
                break;
            case PartyPingKind.Loot:
                batch.FillRectangle(new RectangleF(at.X - size - 1f, at.Y - size - 1f, (size * 2f) + 2f, (size * 2f) + 2f), UiPalette.TextOutline);
                batch.FillRectangle(new RectangleF(at.X - size + 1f, at.Y - size + 1f, (size * 2f) - 2f, (size * 2f) - 2f), color);
                break;
            case PartyPingKind.Go:
            case PartyPingKind.None:
            default:
                batch.DrawCircle(at, size, UiPalette.TextOutline, 16, 4f);
                batch.DrawCircle(at, size, color, 16, 2f);
                batch.FillCircle(at, size * 0.35f, color, 8);
                break;
        }
    }

    private static void Triangle(GeometryBatch batch, Vector2 at, float size, ColorRgba color) =>
        batch.FillTriangle(at with { Y = at.Y - size }, at + new Vector2(size, size * 0.8f), at + new Vector2(-size, size * 0.8f), color);
}
