// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Hud.Codex.Bestiary;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;

namespace Carbon.Desktop.Hud.Activities.Pets;

/// <summary>
/// The six places of the stable: the pet, its level, a flag for the one that is out and, apart from it, a cross for a
/// knocked out one or a mark for a hungry one. A free place is an outline, and one line counts them.
/// </summary>
internal static class PetCells
{
    private const float Figure = 76f;
    private const float Chip = 20f;

    private static readonly ColorRgba s_filled = new(255, 255, 255, 14);
    private static readonly ColorRgba s_chip = new(6, 8, 13, 220);

    public static void DrawSkin(in HudWindowFrame f, in PetWindowLayout layout, PetView pets, int selected)
    {
        for (int i = 0; i < PetWindowLayout.Cells; i++)
        {
            RectangleF cell = layout.Cell(i);
            if (i >= pets.Slots.Count)
            {
                f.Skin.DrawRing(f.SpriteBatch, in cell, 1f, UiPalette.Hairline);
                continue;
            }

            f.Skin.DrawFill(f.SpriteBatch, in cell, s_filled);
            if (i == selected)
            {
                f.Skin.DrawRing(f.SpriteBatch, in cell, 2f, UiPalette.Ember);
            }

            if (f.Mouse is { } at && cell.Contains(at))
            {
                UiBrackets.Draw(f.SpriteBatch, f.Skin, new RectangleF(cell.X - 1f, cell.Y - 1f, cell.Width + 2f, cell.Height + 2f), UiPalette.HoverBracket);
            }

            Signs(in f, in cell, pets.Slots[i], i == pets.ActiveSlot);
        }
    }

    public static void DrawFigures(in HudWindowFrame f, in PetWindowLayout layout, PetView pets)
    {
        if (f.Art is null)
        {
            return;
        }

        for (int i = 0; i < pets.Slots.Count && i < PetWindowLayout.Cells; i++)
        {
            RectangleF cell = layout.Cell(i);
            CreatureFigure.Draw(f.Geometry, f.Art, pets.Slots[i].Species, met: true, new Vector2(cell.Center.X, cell.Y + 46f), Figure, in cell, f.AnimTime);
        }
    }

    public static void DrawText(in HudWindowFrame f, in PetWindowLayout layout, PetView pets, PetWords words)
    {
        for (int i = 0; i < pets.Slots.Count && i < PetWindowLayout.Cells; i++)
        {
            RectangleF cell = layout.Cell(i);
            float width = f.Font.MeasureString(words.CellLevels[i], TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
            Text(in f, words.CellLevels[i], new Vector2(MathF.Round(cell.Right - 6f - width), cell.Bottom - 20f), cell.Width, UiPalette.TextWarm);
            if (pets.Slots[i] is { KnockedOutUntil: null, IsHungry: true })
            {
                Text(in f, "!", new Vector2(Trouble(in cell).Center.X - 2f, cell.Y + 6f), 12f, UiPalette.TextWarm);
            }
        }

        if (words.Free.Length > 0)
        {
            RectangleF line = layout.FreeLine;
            Text(in f, words.Free, new Vector2(line.X, line.Y), line.Width, UiPalette.TextMuted);
        }
    }

    // Each sign has its own shape and place on a dark chip, so none is told by colour alone.
    private static void Signs(in HudWindowFrame f, in RectangleF cell, in PetSlotView pet, bool isOut)
    {
        if (isOut)
        {
            Sign(in f, new RectangleF(cell.X + 4f, cell.Y + 4f, Chip, Chip), UiPixelGlyph.Flag, UiPalette.Ember);
        }

        RectangleF trouble = Trouble(in cell);
        if (pet.KnockedOutUntil is not null)
        {
            Sign(in f, in trouble, UiPixelGlyph.Cross, UiPalette.HpFill);
        }
        else if (pet.IsHungry)
        {
            f.Skin.DrawFill(f.SpriteBatch, in trouble, s_chip);
        }
    }

    private static RectangleF Trouble(in RectangleF cell) => new(cell.Right - Chip - 4f, cell.Y + 4f, Chip, Chip);

    private static void Sign(in HudWindowFrame f, in RectangleF chip, UiPixelGlyph glyph, ColorRgba color)
    {
        f.Skin.DrawFill(f.SpriteBatch, in chip, s_chip);
        UiPixelGlyphs.DrawIn(f.SpriteBatch, f.Skin, glyph, in chip, color);
    }

    private static void Text(in HudWindowFrame f, string text, Vector2 at, float width, ColorRgba color) =>
        UiText.DrawTruncatedOutlinedString(f.SpriteBatch, f.Font, text, at, width, color, UiPalette.TextOutline, UiMetrics.CaptionScale);
}
