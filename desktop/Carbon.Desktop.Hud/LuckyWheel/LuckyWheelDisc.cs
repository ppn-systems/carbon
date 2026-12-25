// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.LuckyWheel;

namespace Carbon.Desktop.Hud.LuckyWheel;

/// <summary>The wheel itself: rarity-tinted wedges, prize icons and amounts, the lit rim and the pointer flapper.</summary>
internal static class LuckyWheelDisc
{
    private const int SubArcSegments = 3;
    private const int Bulbs = 32;

    // The cell an icon on a wedge is drawn in: its icon is 20 units.
    private const float IconCell = 26f;

    private static readonly ColorRgba s_bezelDark = new(24, 18, 36, 250);
    private static readonly ColorRgba s_bezelRim = new(214, 162, 54, 255);
    private static readonly ColorRgba s_hub = new(32, 20, 48, 255);
    private static readonly ColorRgba s_hubInner = new(58, 28, 88, 255);
    private static readonly ColorRgba s_spoke = new(234, 179, 64, 235);

    /// <summary>Gets the wedge under <paramref name="point"/>, or -1.</summary>
    public static int WedgeAt(in LuckyWheelLayout layout, Vector2 point, int count, float angle)
    {
        Vector2 d = point - layout.WheelCenter;
        float distance = d.LengthSquared();
        if (count <= 0 || distance < LuckyWheelLayout.HubRadius * LuckyWheelLayout.HubRadius
            || distance > LuckyWheelLayout.WheelRadius * LuckyWheelLayout.WheelRadius)
        {
            return -1;
        }

        float span = MathF.Tau / count;
        float turned = LuckyWheelSpin.NormalizeAngle(MathF.Atan2(d.Y, d.X) + (MathF.PI * 0.5f) - angle + (span * 0.5f));
        return (int)MathF.Floor(turned / span) % count;
    }

    /// <summary>Gets the box a wedge's icon is in, beside which its card hangs.</summary>
    public static RectangleF IconRect(in LuckyWheelLayout layout, int wedge, int count, float angle)
    {
        Vector2 at = Polar(layout.WheelCenter, CenterAngle(wedge, count, angle), LuckyWheelLayout.IconRadius);
        return new RectangleF(at.X - (IconCell * 0.5f), at.Y - (IconCell * ItemCell.IconCenterShare), IconCell, IconCell);
    }

    public static void DrawGeometry(in HudWindowFrame f, in LuckyWheelLayout layout, LuckyWheelTable table, LuckyWheelSpin spin, int hovered)
    {
        Vector2 center = layout.WheelCenter;
        f.Geometry.FillCircle(center, LuckyWheelLayout.BezelRadius + 3f, s_bezelRim, 48);
        f.Geometry.FillCircle(center, LuckyWheelLayout.BezelRadius, s_bezelDark, 48);
        DrawWedges(in f, center, table, spin, hovered);
        DrawPrizes(in f, in layout, table, spin);
        DrawBulbs(in f, center, spin);

        f.Geometry.FillCircle(center, LuckyWheelLayout.HubRadius + 3f, s_bezelRim, 28);
        f.Geometry.FillCircle(center, LuckyWheelLayout.HubRadius, s_hub, 28);
        f.Geometry.FillCircle(center, LuckyWheelLayout.HubRadius - 7f, s_hubInner, 24);
        BountyTierPalette.DrawDiamondPip(f.Geometry, center, 10f, UiPalette.GoldText);
        BountyTierPalette.DrawDiamondPip(f.Geometry, center, 5f, UiPalette.DiamondText);
        DrawFlapper(in f, center, spin);
    }

    /// <summary>Writes how much each wedge gives, in a text pass.</summary>
    public static void DrawAmounts(in HudWindowFrame f, in LuckyWheelLayout layout, LuckyWheelTable table, LuckyWheelSpin spin)
    {
        Span<char> text = stackalloc char[16];
        for (int i = 0; i < table.Wedges.Length; i++)
        {
            Vector2 at = Polar(layout.WheelCenter, CenterAngle(i, table.Wedges.Length, spin.WheelAngle), LuckyWheelLayout.AmountRadius);
            ReadOnlySpan<char> amount = text[..Compact(table.Wedges[i], text)];
            float width = f.Font.MeasureString(amount, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
            f.SpriteBatch.DrawOutlinedString(
                f.Font, amount, new Vector2(at.X - (width * 0.5f), at.Y - 7f), UiPalette.TextPrimary, UiPalette.TextOutline, 1, UiMetrics.CaptionScale);
        }
    }

    // Gold in thousands reads 1K; everything else x4.
    private static int Compact(LuckyWheelWedge wedge, Span<char> text)
    {
        if (wedge.RewardKind == LuckyWheelRewardKind.Gold && wedge.Amount >= 1000 && wedge.Amount % 1000 == 0
            && (wedge.Amount / 1000).TryFormat(text, out int thousands, default, CultureInfo.InvariantCulture))
        {
            text[thousands] = 'K';
            return thousands + 1;
        }

        text[0] = 'x';
        return wedge.Amount.TryFormat(text[1..], out int digits, default, CultureInfo.InvariantCulture) ? 1 + digits : 1;
    }

    private static float CenterAngle(int wedge, int count, float angle) => angle + (wedge * MathF.Tau / count) - (MathF.PI * 0.5f);

    private static Vector2 Polar(Vector2 center, float angle, float radius) =>
        center + new Vector2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius);

    private static void DrawWedges(in HudWindowFrame f, Vector2 center, LuckyWheelTable table, LuckyWheelSpin spin, int hovered)
    {
        int count = table.Wedges.Length;
        Span<Vector2> triangle = stackalloc Vector2[3];
        Span<Vector2> band = stackalloc Vector2[4];
        for (int i = 0; i < count; i++)
        {
            float start = CenterAngle(i, count, spin.WheelAngle) - (MathF.PI / count);
            float step = MathF.Tau / count / SubArcSegments;
            bool winner = !spin.IsSpinning && spin.HighlightWedgeIndex == i && spin.Wedges.Length > 0;
            ColorRgba rarity = ItemRarityColors.GetBorder(LuckyWheelPrize.Rarity(f.World.Items.Rules, table.Wedges[i]));
            ColorRgba fill = Fill(rarity, (i & 1) != 0, winner, hovered == i);
            ColorRgba edge = new(rarity.R, rarity.G, rarity.B, winner ? (byte)245 : (byte)175);
            for (int s = 0; s < SubArcSegments; s++)
            {
                float a0 = start + (s * step);
                float a1 = a0 + step;
                triangle[0] = center;
                triangle[1] = Polar(center, a0, LuckyWheelLayout.WheelRadius);
                triangle[2] = Polar(center, a1, LuckyWheelLayout.WheelRadius);
                f.Geometry.FillConvexPolygon(triangle, fill);
                band[0] = Polar(center, a0, LuckyWheelLayout.WheelRadius - 8f);
                band[1] = triangle[1];
                band[2] = triangle[2];
                band[3] = Polar(center, a1, LuckyWheelLayout.WheelRadius - 8f);
                f.Geometry.FillConvexPolygon(band, edge);
            }
        }
    }

    private static void DrawPrizes(in HudWindowFrame f, in LuckyWheelLayout layout, LuckyWheelTable table, LuckyWheelSpin spin)
    {
        Vector2 center = layout.WheelCenter;
        int count = table.Wedges.Length;
        for (int i = 0; i < count; i++)
        {
            LuckyWheelWedge wedge = table.Wedges[i];
            float boundary = CenterAngle(i, count, spin.WheelAngle) - (MathF.PI / count);
            f.Geometry.DrawLine(
                Polar(center, boundary, LuckyWheelLayout.HubRadius), Polar(center, boundary, LuckyWheelLayout.WheelRadius), s_spoke, 1.6f);
            f.Geometry.FillCircle(Polar(center, boundary, LuckyWheelLayout.WheelRadius - 4f), 3f, UiPalette.GoldText, 10);

            Vector2 at = Polar(center, CenterAngle(i, count, spin.WheelAngle), LuckyWheelLayout.IconRadius);
            ColorRgba rarity = ItemRarityColors.GetBorder(LuckyWheelPrize.Rarity(f.World.Items.Rules, wedge));
            f.Geometry.FillCircle(at, 15.5f, new ColorRgba(12, 14, 24, 210), 16);
            f.Geometry.FillCircle(at, 13.5f, new ColorRgba(rarity.R, rarity.G, rarity.B, 52), 16);
            ItemCellState state = LuckyWheelPrize.Cell(f.World.Items.Rules, wedge) with { Rarity = default };
            LuckyWheelPrize.DrawIcon(f.Geometry, f.Art, IconRect(in layout, i, count, spin.WheelAngle), in state, wedge, f.AnimTime, f.Quality);
        }
    }

    private static void DrawBulbs(in HudWindowFrame f, Vector2 center, LuckyWheelSpin spin)
    {
        int chase = (int)(f.AnimTime * (spin.IsSpinning ? 14f : 3.2f)) % Bulbs;
        for (int bulb = 0; bulb < Bulbs; bulb++)
        {
            bool lit = ((bulb + chase) & 1) == 0;
            f.Geometry.FillCircle(
                Polar(center, (bulb * MathF.Tau / Bulbs) - (MathF.PI * 0.5f), 175f),
                lit ? 3.4f : 2.5f,
                lit ? new ColorRgba(254, 240, 138, 255) : new ColorRgba(180, 83, 9, 190),
                10);
        }
    }

    private static void DrawFlapper(in HudWindowFrame f, Vector2 center, LuckyWheelSpin spin)
    {
        Vector2 pivot = new(center.X, center.Y - LuckyWheelLayout.BezelRadius - 6f);
        float kick = spin.FlapperKick * 0.42f;
        Span<Vector2> pointer =
        [
            pivot + new Vector2(-10f, -6f),
            pivot + new Vector2(10f, -6f),
            pivot + new Vector2(MathF.Sin(kick) * 24f, MathF.Cos(kick) * 24f),
        ];
        f.Geometry.FillConvexPolygon(pointer, UiPalette.GoldText);
        f.Geometry.FillCircle(pivot, 6f, s_bezelRim, 14);
        f.Geometry.FillCircle(pivot, 3f, new ColorRgba(255, 251, 235, 255), 10);
    }

    // The wedge's ground is its rarity colour, darkened, every other one a little more.
    private static ColorRgba Fill(ColorRgba rarity, bool alternate, bool winner, bool hover)
    {
        float share = (alternate ? 0.34f : 0.42f) + (winner ? 0.3f : hover ? 0.14f : 0f);
        return new ColorRgba((byte)(rarity.R * share), (byte)(rarity.G * share), (byte)(rarity.B * share), 246);
    }
}
