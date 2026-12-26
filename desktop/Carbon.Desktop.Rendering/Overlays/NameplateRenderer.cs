// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>Paints the plates <see cref="NameplateLayout"/> placed: shapes in one call, text in the other.</summary>
internal static class NameplateRenderer
{
    public static void DrawGeometry(GeometryBatch batch, ReadOnlySpan<NameplatePlate> plates, float animTime, bool reduceFlashes)
    {
        for (int i = 0; i < plates.Length; i++)
        {
            ref readonly NameplatePlate plate = ref plates[i];
            if (plate.Alpha <= 0f)
            {
                continue;
            }

            if (plate.BarWidth <= 0f)
            {
                DrawMarks(batch, in plate);
            }

            float barTop = plate.Bottom - plate.Scale.Line(1f) - plate.BarHeight;
            if (plate.BarWidth > 0f)
            {
                DrawBar(batch, in plate, barTop, animTime, reduceFlashes);
            }

            if (plate.Title is not null && plate.NameFont is not null)
            {
                RectangleF quad = plate.TextQuad;
                NameplateStyle.DrawSoftQuad(batch, in quad, plate.Alpha, plate.Scale);
            }
        }
    }

    public static void DrawText(SpriteBatch spriteBatch, ReadOnlySpan<NameplatePlate> plates)
    {
        for (int i = 0; i < plates.Length; i++)
        {
            ref readonly NameplatePlate plate = ref plates[i];
            if (plate.Alpha <= 0f || plate.Title is not { } title || plate.NameFont is not { } nameFont)
            {
                continue;
            }

            OverlayScale scale = plate.Scale;
            float nameY = plate.TextBottom - plate.LineHeight;
            float x = MathF.Floor(plate.CentreX - (plate.NameRowWidth * 0.5f));
            ColorRgba outline = NameplateStyle.Fade(UiPalette.TextOutline, plate.Alpha);
            if (title.Level.Length > 0)
            {
                spriteBatch.DrawOutlinedString(nameFont, title.Level, scale.Units(x, nameY), NameplateStyle.Fade(plate.LevelColor, plate.Alpha), outline, 1f);
                x += scale.Round(title.LevelWidth + NameplatePlate.LevelGap);
            }
            else
            {
                x = MathF.Floor(plate.CentreX - (title.NameWidth * scale.Pixels * 0.5f));
            }

            spriteBatch.DrawOutlinedString(nameFont, title.Name, scale.Units(x, nameY), NameplateStyle.Fade(plate.NameColor, plate.Alpha), outline, 1f);
            if (title.Realm.Length > 0 && plate.RealmFont is { } realmFont)
            {
                Vector2 realm = scale.Units(plate.CentreX - (title.RealmWidth * scale.Pixels * 0.5f), nameY - plate.RealmHeight);
                spriteBatch.DrawOutlinedString(realmFont, title.Realm, realm, NameplateStyle.Fade(plate.RealmColor, plate.Alpha), outline, 1f);
            }
        }
    }

    // The diamonds of a plate without a bar: beside its name, or alone in its place.
    private static void DrawMarks(GeometryBatch batch, in NameplatePlate plate)
    {
        float step = plate.Scale.Round(NameplatePlate.DiamondStep);
        bool named = plate.Title is not null;
        float x = named
            ? MathF.Floor(plate.CentreX - (plate.NameRowWidth * 0.5f)) - plate.Scale.Round(8f)
            : plate.CentreX + MathF.Floor((plate.Shows.Diamonds - 1) * step * 0.5f);
        float y = named ? plate.TextBottom - MathF.Floor(plate.LineHeight * 0.5f) : plate.Bottom - plate.Scale.Round(4f);
        for (int i = 0; i < plate.Shows.Diamonds; i++)
        {
            NameplateStyle.DrawDiamond(batch, new Vector2(x - (i * step), y), plate.Scale.Round(6f), plate.Accent, plate.Alpha, plate.Scale);
        }
    }

    private static void DrawBar(GeometryBatch batch, in NameplatePlate plate, float top, float animTime, bool reduceFlashes)
    {
        float width = plate.BarWidth;
        float height = plate.BarHeight;
        float alpha = plate.Alpha;
        float x = MathF.Floor(plate.CentreX - (width * 0.5f));
        float pulse = reduceFlashes ? 1f : MathF.Abs(MathF.Sin(animTime * 18f));
        ColorRgba border = plate.Attacking
            ? new ColorRgba(248, 113, 113, (byte)(180 + (75 * pulse)))
            : new ColorRgba(8, 12, 20, 240);

        float line = plate.Scale.Line(1f);
        batch.FillRectangle(new RectangleF(x - line, top - line, width + (line * 2f), height + (line * 2f)), NameplateStyle.Fade(border, alpha));
        batch.FillRectangle(new RectangleF(x, top, width, height), NameplateStyle.Fade(new ColorRgba(22, 30, 46, 240), alpha));

        // White-amber ghost damage trail smoothly catching up to actual HP
        float ghost = width * plate.Ghost;
        if (ghost > 0.5f)
        {
            batch.FillRectangle(new RectangleF(x, top, ghost, height), NameplateStyle.Fade(new ColorRgba(253, 224, 71, 215), alpha));
        }

        float fill = width * plate.Health;
        if (fill > 0.5f)
        {
            batch.FillRectangle(new RectangleF(x, top, fill, height), NameplateStyle.Fade(plate.Fill, alpha));
            batch.FillRectangle(new RectangleF(x, top, fill, plate.Scale.Line(2f)), NameplateStyle.Fade(new ColorRgba(255, 255, 255, 85), alpha));
        }

        if (plate.Shows.Bar == PlateBar.Target)
        {
            for (int segment = 1; segment <= 3; segment++)
            {
                float tick = MathF.Floor(x + (width * segment * 0.25f));
                batch.FillRectangle(new RectangleF(tick, top, line, height), NameplateStyle.Fade(new ColorRgba(8, 12, 20, 150), alpha));
            }
        }

        for (int i = 0; i < plate.Shows.Diamonds; i++)
        {
            Vector2 centre = new(x - plate.Scale.Round(6f) - (i * plate.Scale.Round(NameplatePlate.DiamondStep)), top + MathF.Floor(height * 0.5f));
            NameplateStyle.DrawDiamond(batch, centre, plate.Scale.Round(6f), plate.Accent, alpha, plate.Scale);
        }
    }
}
