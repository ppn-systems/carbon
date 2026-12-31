// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.Codex.Bestiary;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.ArtPixels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Activities.Bounties.Rendering;

/// <summary>
/// The stage of the chosen contract: a sealed poster with the sign of its rank until it is taken, then the creature, and
/// for a moment after it is handed in a wax seal pressed on it.
/// </summary>
internal sealed class BountyStagePainter
{
    private const float CreatureSize = 128f;
    private const float Middle = 0.49f;
    private const float SheetW = 118f;
    private const float SheetH = 136f;
    private const float SheetCell = 4f;
    private const float SignCell = 7f;
    private const float WaxRadius = 26f;
    private const float WaxCell = 4f;
    private const float Strength = 1.6f;

    private static readonly ColorRgba s_paper = new(206, 180, 134, 255);
    private static readonly ColorRgba s_paperLight = new(232, 212, 170, 255);
    private static readonly ColorRgba s_paperShade = new(150, 122, 82, 255);
    private static readonly ColorRgba s_wax = new(158, 38, 34, 255);
    private static readonly ColorRgba s_waxLight = new(204, 72, 58, 255);
    private static readonly ColorRgba s_waxShade = new(96, 18, 20, 255);

    private (int Slot, bool Revealed) _shown = (-1, false);
    private float _came = -100f;

    public void DrawGeometry(in HudWindowFrame f, in BountyPage page, BountyContractView c, in RectangleF stage, in ThingStageStyle style, float paidSince)
    {
        // What changes on the stage swells into place.
        if (_shown != (c.SlotIndex, page.Revealed))
        {
            _shown = (c.SlotIndex, page.Revealed);
            _came = f.AnimTime;
        }

        float age = f.AnimTime - _came;
        float scale = ThingStageMotion.Scale(age, style.ReduceMotion);
        Vector2 center = new(stage.Center.X, stage.Y + MathF.Round(stage.Height * Middle));
        ColorRgba accent = BountyTierPalette.For(c.Tier).Accent;
        ThingStage.DrawLight(
            f.Geometry, in stage, center, CreatureSize, accent, ThingStageMotion.Flare(age, style.ReduceFlashes), style.Light, Strength, 0.44f);
        if (!page.Revealed)
        {
            Sheet(f.Geometry, c, center, scale, accent);
            return;
        }

        if (f.Art is { } art)
        {
            CreatureFigure.Draw(f.Geometry, art, c.TargetId, met: true, center, CreatureSize * scale, in stage, f.AnimTime);
        }

        if (page.Pane == BountyPaneKind.Paid)
        {
            StageMoment moment = HandInMoment.Look(paidSince, f.AnimTime, in style);
            if (moment.Running)
            {
                Seal(f.Geometry, c.Tier, new Vector2(stage.Center.X + 62f, stage.Bottom - 46f), in moment);
            }
        }
    }

    // A sheet of paper with its corner cells cut, the sign drawn on it and a drop of wax holding it shut.
    private static void Sheet(GeometryBatch batch, BountyContractView c, Vector2 center, float scale, ColorRgba accent)
    {
        float width = MathF.Round(SheetW * scale);
        float height = MathF.Round(SheetH * scale);
        RectangleF sheet = new(MathF.Floor(center.X - (width * 0.5f)), MathF.Floor(center.Y - (height * 0.5f) + 2f), width, height);
        batch.FillRectangle(new RectangleF(sheet.X + SheetCell, sheet.Y, sheet.Width - (SheetCell * 2f), sheet.Height), s_paper);
        batch.FillRectangle(new RectangleF(sheet.X, sheet.Y + SheetCell, SheetCell, sheet.Height - (SheetCell * 2f)), s_paper);
        batch.FillRectangle(new RectangleF(sheet.Right - SheetCell, sheet.Y + SheetCell, SheetCell, sheet.Height - (SheetCell * 2f)), s_paper);
        batch.FillRectangle(new RectangleF(sheet.X + SheetCell, sheet.Y, sheet.Width - (SheetCell * 2f), SheetCell), s_paperLight);
        batch.FillRectangle(new RectangleF(sheet.X + SheetCell, sheet.Bottom - SheetCell, sheet.Width - (SheetCell * 2f), SheetCell), s_paperShade);

        // The sign in the rank's colour, darkened so that it reads on paper.
        ColorRgba ink = new((byte)(accent.R * 0.55f), (byte)(accent.G * 0.45f), (byte)(accent.B * 0.45f), 255);
        BountyRankSign.Draw(batch, c.Tier, new Vector2(sheet.Center.X, sheet.Y + (sheet.Height * 0.43f)), SignCell * scale * 0.86f, ink);
        Wax(batch, new Vector2(sheet.Center.X, sheet.Bottom - 16f), 14f * scale, 255);
    }

    /// <summary>The wax seal of a handed-in contract, with the sign of its rank.</summary>
    public static void Seal(GeometryBatch batch, BountyTier tier, Vector2 center, in StageMoment moment)
    {
        // On the art grid, or the creature, which is laid over the sharp shapes, would hide it.
        using ArtPixelScope scope = InterfaceArt.Scope(batch);
        byte alpha = (byte)(255f * moment.Opacity);
        Wax(batch, center, WaxRadius * moment.Scale, alpha);
        BountyRankSign.Draw(batch, tier, center, 2f * moment.Scale, s_waxLight.WithAlpha(alpha));
    }

    // A disc of wax in whole cells, lighter above and darker below, with drips at its rim.
    private static void Wax(GeometryBatch batch, Vector2 center, float radius, byte alpha)
    {
        float cell = MathF.Max(2f, MathF.Round(radius / WaxRadius * WaxCell));
        int rows = (int)MathF.Round(radius / cell);
        for (int y = -rows; y <= rows; y++)
        {
            float t = y / (rows + 0.5f);
            float half = MathF.Round(radius * MathF.Sqrt(MathF.Max(0f, 1f - (t * t))) / cell) * cell;
            ColorRgba tone = y <= -rows + 1 ? s_waxLight : y >= rows - 1 ? s_waxShade : s_wax;
            float wide = half + ((y & 1) == 0 && y != -rows && y != rows ? cell : 0f);
            batch.FillRectangle(new RectangleF(center.X - wide, center.Y + (y * cell) - (cell * 0.5f), wide * 2f, cell), tone.WithAlpha(alpha));
        }
    }
}
