// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// Dark-fantasy metallic palettes and zero-allocation procedural vector emblems for bounty tiers (ADR-077).
/// </summary>
internal static class BountyTierPalette
{
    public static BountyTierStyle For(BountyTier tier) => tier switch
    {
        BountyTier.Bronze => new(
            Accent: new ColorRgba(208, 136, 82, 255),
            Fill: new ColorRgba(44, 26, 16, 238),
            Rim: new ColorRgba(162, 98, 54, 238)),
        BountyTier.Iron => new(
            Accent: new ColorRgba(178, 196, 218, 255),
            Fill: new ColorRgba(24, 31, 42, 238),
            Rim: new ColorRgba(120, 138, 162, 238)),
        BountyTier.Silver => new(
            Accent: new ColorRgba(138, 214, 250, 255),
            Fill: new ColorRgba(18, 34, 50, 240),
            Rim: new ColorRgba(92, 168, 214, 242)),
        BountyTier.Gold or _ => new(
            Accent: new ColorRgba(248, 198, 74, 255),
            Fill: new ColorRgba(50, 36, 12, 242),
            Rim: new ColorRgba(216, 158, 44, 248)),
    };

    public static void DrawCrest(GeometryBatch batch, in RectangleF rect, BountyTier tier, bool dimmed)
    {
        BountyTierStyle style = For(tier);
        ColorRgba fill = dimmed ? new ColorRgba(16, 19, 26, 220) : style.Fill;
        ColorRgba rim = dimmed ? UiPalette.BorderSubtle : style.Rim;
        ColorRgba accent = dimmed ? UiPalette.TextMuted : style.Accent;

        batch.FillRectangle(rect, fill);
        batch.DrawRectangle(rect, rim, 1.5f);

        RectangleF inner = new(rect.X + 4f, rect.Y + 4f, rect.Width - 8f, rect.Height - 8f);
        batch.DrawRectangle(inner, new ColorRgba(accent.R, accent.G, accent.B, dimmed ? (byte)60 : (byte)110), 1f);

        float cx = rect.X + (rect.Width * 0.5f);
        float cy = rect.Y + (rect.Height * 0.5f);

        // Top & bottom decorative tier pips inside the crest.
        DrawDiamondPip(batch, new Vector2(cx, rect.Y + 6f), 2.5f, accent);
        DrawDiamondPip(batch, new Vector2(cx, rect.Y + rect.Height - 6f), 2.5f, accent);

        // Procedural rank bars (I, II, III, or IV crown) centered inside the crest.
        int rank = (int)tier + 1;
        if (rank <= 3)
        {
            const float barW = 3.5f;
            const float barH = 16f;
            const float gap = 4.5f;
            float totalW = (rank * barW) + ((rank - 1) * gap);
            float startX = cx - (totalW * 0.5f);
            float barY = cy - (barH * 0.5f);
            for (int i = 0; i < rank; i++)
            {
                batch.FillRectangle(new RectangleF(startX + (i * (barW + gap)), barY, barW, barH), accent);
            }
        }
        else
        {
            // Apex Gold crest: central diamond + flanking pillars + crown bar.
            DrawDiamondPip(batch, new Vector2(cx, cy), 8f, accent);
            batch.FillRectangle(new RectangleF(cx - 12f, cy - 8f, 3f, 16f), accent);
            batch.FillRectangle(new RectangleF(cx + 9f, cy - 8f, 3f, 16f), accent);
            batch.FillRectangle(new RectangleF(cx - 10f, cy - 12f, 20f, 2.5f), accent);
        }
    }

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

    public static void DrawProgressBar(GeometryBatch batch, in RectangleF bar, float ratio, ColorRgba fill)
    {
        batch.FillRectangle(new RectangleF(bar.X - 1f, bar.Y - 1f, bar.Width + 2f, bar.Height + 2f), UiPalette.BarRim);
        batch.FillRectangle(bar, UiPalette.BarTrack);
        float clamped = Math.Clamp(ratio, 0f, 1f);
        if (clamped > 0.005f)
        {
            float w = MathF.Max(2f, bar.Width * clamped);
            batch.FillRectangle(new RectangleF(bar.X, bar.Y, w, bar.Height), fill);
            batch.FillRectangle(new RectangleF(bar.X, bar.Y, w, 1.5f), UiPalette.BarHighlight);
        }
    }
}
