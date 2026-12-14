// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// Dark-fantasy metallic palettes and zero-allocation procedural vector emblems for 8 bounty tiers (ADR-077).
/// </summary>
internal static class BountyTierPalette
{
    public static BountyTierStyle For(BountyTier tier) => tier switch
    {
        BountyTier.Wood => new(
            Accent: new ColorRgba(176, 134, 92, 255),
            Fill: new ColorRgba(34, 24, 16, 238),
            Rim: new ColorRgba(126, 92, 60, 238)),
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
        BountyTier.Gold => new(
            Accent: new ColorRgba(248, 198, 74, 255),
            Fill: new ColorRgba(50, 36, 12, 242),
            Rim: new ColorRgba(216, 158, 44, 248)),
        BountyTier.Platinum => new(
            Accent: new ColorRgba(116, 238, 214, 255),
            Fill: new ColorRgba(16, 40, 42, 242),
            Rim: new ColorRgba(72, 186, 168, 246)),
        BountyTier.Mythril => new(
            Accent: new ColorRgba(192, 140, 252, 255),
            Fill: new ColorRgba(34, 20, 52, 244),
            Rim: new ColorRgba(148, 92, 216, 248)),
        BountyTier.Mythic or _ => new(
            Accent: new ColorRgba(252, 114, 114, 255),
            Fill: new ColorRgba(52, 16, 22, 246),
            Rim: new ColorRgba(216, 68, 78, 250)),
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
        batch.DrawRectangle(inner, new ColorRgba(accent.R, accent.G, accent.B, dimmed ? (byte)50 : (byte)110), 1f);

        float cx = rect.X + (rect.Width * 0.5f);
        float cy = rect.Y + (rect.Height * 0.5f);

        DrawDiamondPip(batch, new Vector2(cx, rect.Y + 6f), 2.2f, accent);
        DrawDiamondPip(batch, new Vector2(cx, rect.Y + rect.Height - 6f), 2.2f, accent);

        int rank = (int)tier + 1;
        if (rank <= 4)
        {
            float barW = rank == 4 ? 2.5f : 3f;
            float barH = 14f;
            float gap = rank == 4 ? 3f : 4f;
            float totalW = (rank * barW) + ((rank - 1) * gap);
            float startX = cx - (totalW * 0.5f);
            float barY = cy - (barH * 0.5f);
            for (int i = 0; i < rank; i++)
            {
                batch.FillRectangle(new RectangleF(startX + (i * (barW + gap)), barY, barW, barH), accent);
            }
        }
        else if (rank <= 6)
        {
            DrawDiamondPip(batch, new Vector2(cx, cy), 6.5f, accent);
            if (rank == 6)
            {
                batch.FillRectangle(new RectangleF(cx - 10f, cy - 1.5f, 4f, 3f), accent);
                batch.FillRectangle(new RectangleF(cx + 6f, cy - 1.5f, 4f, 3f), accent);
            }
        }
        else
        {
            // Mythril & Mythic apex crests: crowned twin-pillar insignia.
            DrawDiamondPip(batch, new Vector2(cx, cy + 1f), 6.5f, accent);
            batch.FillRectangle(new RectangleF(cx - 11f, cy - 6f, 2.5f, 13f), accent);
            batch.FillRectangle(new RectangleF(cx + 8.5f, cy - 6f, 2.5f, 13f), accent);
            batch.FillRectangle(new RectangleF(cx - 9f, cy - 10f, 18f, 2f), accent);
            if (rank == 8)
            {
                DrawDiamondPip(batch, new Vector2(cx, cy - 12f), 2.5f, accent);
            }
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

    public static void DrawTicketIcon(GeometryBatch batch, Vector2 center, bool dimmed)
    {
        ColorRgba outer = dimmed ? new ColorRgba(110, 90, 56, 180) : new ColorRgba(245, 158, 11, 255);
        ColorRgba inner = dimmed ? new ColorRgba(68, 36, 36, 180) : new ColorRgba(153, 27, 27, 255);
        ColorRgba star = dimmed ? new ColorRgba(130, 120, 80, 180) : new ColorRgba(253, 224, 71, 255);
        batch.FillRectangle(new RectangleF(center.X - 6f, center.Y - 4f, 12f, 8f), outer);
        batch.FillRectangle(new RectangleF(center.X - 4.5f, center.Y - 2.5f, 9f, 5f), inner);
        DrawDiamondPip(batch, center, 2f, star);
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
