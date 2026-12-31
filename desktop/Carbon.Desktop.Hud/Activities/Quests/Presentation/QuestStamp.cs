// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.ArtPixels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Activities.Quests.Presentation;

/// <summary>"Done", stamped in cells over the stage of a letter that was just handed in.</summary>
internal static class QuestStamp
{
    private const float Cell = 3f;
    private const float PadX = 18f;
    private const float Height = 36f;
    private const float Foot = 22f;

    private static readonly ColorRgba s_ground = new(8, 20, 16, 235);

    public static void DrawGeometry(in HudWindowFrame f, in RectangleF stage, float since, in ThingStageStyle style)
    {
        StageMoment moment = HandInMoment.Look(since, f.AnimTime, in style);
        if (!moment.Running)
        {
            return;
        }

        Mark(f.Geometry, Plate(in f, in stage, moment.Scale), moment.Opacity);
    }

    /// <summary>The plate with its corner cells cut, a frame two cells thick and a thin inner line: a seal of squares.</summary>
    public static void Mark(GeometryBatch batch, in RectangleF plate, float opacity)
    {
        // On the art grid, or the figure on the stage, which is laid over the sharp shapes, would hide it.
        using ArtPixelScope scope = InterfaceArt.Scope(batch);
        byte alpha = (byte)(255f * opacity);
        ColorRgba ink = UiPalette.SuccessText.WithAlpha(alpha);
        Notched(batch, plate, s_ground.WithAlpha((byte)(s_ground.A * opacity)), Cell * 2f);
        Frame(batch, plate, ink, Cell, Cell * 2f);
        RectangleF inner = new(plate.X + (Cell * 2f), plate.Y + (Cell * 2f), plate.Width - (Cell * 4f), plate.Height - (Cell * 4f));
        Frame(batch, inner, ink.WithAlpha((byte)(alpha * 0.45f)), Cell, Cell);
    }

    public static void DrawText(in HudWindowFrame f, in RectangleF stage, float since, in ThingStageStyle style)
    {
        StageMoment moment = HandInMoment.Look(since, f.AnimTime, in style);
        if (!moment.Running)
        {
            return;
        }

        string word = GameText.Get("quest.done");
        float scale = UiMetrics.TitleScale * moment.Scale;
        RectangleF plate = Plate(in f, in stage, moment.Scale);
        Vector2 size = new(f.Font.MeasureString(word, TextLayoutOptions.Default, scale).Width, f.Font.LineHeight * scale);
        Vector2 at = new(MathF.Floor(plate.Center.X - (size.X * 0.5f)), MathF.Floor(plate.Center.Y - (size.Y * 0.5f)));
        byte alpha = (byte)(255f * moment.Opacity);
        f.SpriteBatch.DrawOutlinedString(f.Font, word, at, UiPalette.SuccessText.WithAlpha(alpha), UiPalette.TextOutline.WithAlpha(alpha), scale);
    }

    private static RectangleF Plate(in HudWindowFrame f, in RectangleF stage, float scale)
    {
        float wide = f.Font.MeasureString(GameText.Get("quest.done"), TextLayoutOptions.Default, UiMetrics.TitleScale).Width + (PadX * 2f);
        float width = MathF.Round(wide * scale / Cell) * Cell;
        float height = MathF.Round(Height * scale / Cell) * Cell;
        Vector2 center = new(stage.Center.X, stage.Bottom - Foot);
        return new RectangleF(MathF.Floor(center.X - (width * 0.5f)), MathF.Floor(center.Y - (height * 0.5f)), width, height);
    }

    private static void Notched(GeometryBatch batch, in RectangleF plate, ColorRgba color, float notch)
    {
        batch.FillRectangle(new RectangleF(plate.X + notch, plate.Y, plate.Width - (notch * 2f), notch), color);
        batch.FillRectangle(new RectangleF(plate.X, plate.Y + notch, plate.Width, plate.Height - (notch * 2f)), color);
        batch.FillRectangle(new RectangleF(plate.X + notch, plate.Bottom - notch, plate.Width - (notch * 2f), notch), color);
    }

    // Four sides of squares, the corners left open by one notch.
    private static void Frame(GeometryBatch batch, in RectangleF r, ColorRgba color, float thick, float notch)
    {
        batch.FillRectangle(new RectangleF(r.X + notch, r.Y, r.Width - (notch * 2f), thick), color);
        batch.FillRectangle(new RectangleF(r.X + notch, r.Bottom - thick, r.Width - (notch * 2f), thick), color);
        batch.FillRectangle(new RectangleF(r.X, r.Y + notch, thick, r.Height - (notch * 2f)), color);
        batch.FillRectangle(new RectangleF(r.Right - thick, r.Y + notch, thick, r.Height - (notch * 2f)), color);
        batch.FillRectangle(new RectangleF(r.X + thick, r.Y + thick, thick, thick), color);
        batch.FillRectangle(new RectangleF(r.Right - (thick * 2f), r.Y + thick, thick, thick), color);
        batch.FillRectangle(new RectangleF(r.X + thick, r.Bottom - (thick * 2f), thick, thick), color);
        batch.FillRectangle(new RectangleF(r.Right - (thick * 2f), r.Bottom - (thick * 2f), thick, thick), color);
    }
}
