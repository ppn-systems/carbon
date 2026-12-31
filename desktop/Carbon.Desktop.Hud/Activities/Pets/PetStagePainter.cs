// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Pets;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Hud.Codex.Bestiary;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;

namespace Carbon.Desktop.Hud.Activities.Pets;

/// <summary>
/// The chosen pet on its stage, larger from the levels the game says, with its moments; a knocked out one lies in the
/// dark under the time it has left.
/// </summary>
/// <param name="time">The clock a knocked out pet's wait is counted down by.</param>
internal sealed class PetStagePainter(TimeProvider time)
{
    private const float FigureTop = 82f;
    private const int RingCells = 20;
    private const float RingCell = 8f;

    private static readonly ColorRgba s_dark = new(6, 8, 13, 170);
    private static readonly ColorRgba s_light = new(255, 214, 140, 255);
    private static readonly ColorRgba s_spark = new(255, 250, 230, 255);

    private readonly char[] _clock = new char[5];

    public static float SizeOf(int level) => PetSizes.StepOf(level) switch { 0 => 112f, 1 => 128f, _ => 144f };

    public static void DrawSkin(in HudWindowFrame f, in PetWindowLayout layout) =>
        ThingStage.DrawWell(f.SpriteBatch, f.Skin, layout.Stage);

    public void DrawFigure(in HudWindowFrame f, in PetWindowLayout layout, in PetSlotView pet, int slot, PetMoments moments, in ThingStageStyle style)
    {
        if (f.Art is null)
        {
            return;
        }

        RectangleF stage = layout.Stage;
        float size = SizeOf(pet.Level);
        Vector2 center = new(stage.Center.X, stage.Y + FigureTop);
        StageMoment moment = moments.Look(slot, f.AnimTime, in style);
        float flare = moment.Running ? moment.Opacity * (style.ReduceFlashes ? 0.35f : 1f) : 0f;
        ThingStage.DrawLight(f.Geometry, in stage, center, size, s_light, flare * 0.6f, style.Light, shadowShare: 0.38f);
        if (moment.Running && moments.Result == PetResult.LevelUp && style.Light != GraphicsQuality.Low)
        {
            float radius = style.ReduceMotion ? 120f : 56f + (112f * moments.Opened(f.AnimTime));
            Ring(in f, center, radius, s_spark.WithAlpha((byte)(255f * flare)), in stage);
        }

        center.Y -= moments.Lift(slot, f.AnimTime, in style);
        CreatureFigure.Draw(f.Geometry, f.Art, pet.Species, met: true, center, size, in stage, pet.KnockedOutUntil is null ? f.AnimTime : 0f);
    }

    public void DrawText(in HudWindowFrame f, in PetWindowLayout layout, in PetSlotView pet)
    {
        if (pet.KnockedOutUntil is not { } until)
        {
            return;
        }

        RectangleF stage = layout.Stage;
        f.Skin.DrawFill(f.SpriteBatch, in stage, s_dark);
        ReadOnlySpan<char> clock = this.Clock(until - time.GetUtcNow());
        const float Scale = 2f;
        float width = f.Font.MeasureString(clock, TextLayoutOptions.Default, Scale).Width;
        UiText.DrawTruncatedOutlinedString(
            f.SpriteBatch, f.Font, clock, new Vector2(MathF.Round(stage.Center.X - (width * 0.5f)), stage.Center.Y - 20f), stage.Width,
            UiPalette.TextPrimary, UiPalette.TextOutline, Scale);
    }

    // Minutes and seconds, written into the same letters each frame.
    private ReadOnlySpan<char> Clock(TimeSpan left)
    {
        int seconds = Math.Clamp((int)Math.Ceiling(left.TotalSeconds), 0, (99 * 60) + 59);
        int minutes = seconds / 60;
        seconds %= 60;
        _clock[0] = (char)('0' + (minutes / 10));
        _clock[1] = (char)('0' + (minutes % 10));
        _clock[2] = ':';
        _clock[3] = (char)('0' + (seconds / 10));
        _clock[4] = (char)('0' + (seconds % 10));
        return _clock;
    }

    // A ring of square cells: the world's own shape for light.
    private static void Ring(in HudWindowFrame f, Vector2 center, float radius, ColorRgba color, in RectangleF stage)
    {
        for (int i = 0; i < RingCells; i++)
        {
            float angle = MathF.Tau * i / RingCells;
            RectangleF cell = new(
                MathF.Round(center.X + (MathF.Cos(angle) * radius) - (RingCell * 0.5f)),
                MathF.Round(center.Y + (MathF.Sin(angle) * MathF.Min(radius * 0.8f, 72f)) - (RingCell * 0.5f)),
                RingCell,
                RingCell);
            if (cell.Y >= stage.Y && cell.Bottom <= stage.Bottom)
            {
                f.Geometry.FillRectangle(cell, color);
            }
        }
    }
}
