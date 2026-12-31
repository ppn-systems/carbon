// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Activities.Bounties.Rendering;

/// <summary>
/// The accent colour of each of the 8 bounty ranks (ADR-077), and the coin and diamond pips the lucky wheel also draws.
/// </summary>
internal static class BountyTierPalette
{
    public static BountyTierStyle For(BountyTier tier) => tier switch
    {
        BountyTier.Wood => new(
            Accent: new ColorRgba(176, 134, 92, 255)),
        BountyTier.Bronze => new(
            Accent: new ColorRgba(208, 136, 82, 255)),
        BountyTier.Iron => new(
            Accent: new ColorRgba(178, 196, 218, 255)),
        BountyTier.Silver => new(
            Accent: new ColorRgba(138, 214, 250, 255)),
        BountyTier.Gold => new(
            Accent: new ColorRgba(248, 198, 74, 255)),
        BountyTier.Platinum => new(
            Accent: new ColorRgba(116, 238, 214, 255)),
        BountyTier.Mythril => new(
            Accent: new ColorRgba(192, 140, 252, 255)),
        BountyTier.Mythic or _ => new(
            Accent: new ColorRgba(252, 114, 114, 255)),
    };

    public static void DrawGoldCoin(GeometryBatch batch, Vector2 center, float radius, bool dimmed)
    {
        ColorRgba outer = dimmed ? new ColorRgba(110, 96, 62, 200) : new ColorRgba(224, 170, 52, 255);
        ColorRgba inner = dimmed ? new ColorRgba(140, 126, 86, 200) : new ColorRgba(252, 222, 118, 255);
        batch.FillCircle(center, radius, outer, 12);
        batch.FillCircle(center, MathF.Max(1.5f, radius * 0.55f), inner, 10);
    }

    public static void DrawDiamondPip(GeometryBatch batch, Vector2 center, float halfSize, ColorRgba color)
    {
        Span<Vector2> poly =
        [
            new Vector2(center.X, center.Y - halfSize),
            new Vector2(center.X + halfSize, center.Y),
            new Vector2(center.X, center.Y + halfSize),
            new Vector2(center.X - halfSize, center.Y),
        ];
        batch.FillConvexPolygon(poly, color);
    }
}
