// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Overlays.Plates;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Overlays.Nameplates;

/// <summary>Paints the plates <see cref="NameplateLayout"/> placed: shapes in one call, text in the other.</summary>
internal static class NameplateRenderer
{
    public static void DrawGeometry(GeometryBatch batch, ReadOnlySpan<NameplatePlate> plates)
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

            if (plate.Shows.Goal)
            {
                DrawGoalSign(batch, in plate);
            }

            float barTop = plate.Bottom - plate.Scale.Line(1f) - plate.BarHeight;
            if (plate.BarWidth > 0f)
            {
                DrawBar(batch, in plate, barTop);
            }

            if (plate.Title is not null && plate.NameFont is not null)
            {
                RectangleF name = plate.RowQuad(titleRow: false);
                RectangleF title = plate.RowQuad(titleRow: true);
                NameplateStyle.DrawSoftQuad(batch, in name, plate.Alpha, plate.Scale, rimAbove: title.Width <= 0f);
                if (title.Width > 0f)
                {
                    NameplateStyle.DrawSoftQuad(batch, in title, plate.Alpha, plate.Scale, rimBelow: false);
                }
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
            if (title.Lead.Length > 0)
            {
                spriteBatch.DrawOutlinedString(nameFont, title.Lead, scale.Units(x, nameY), NameplateStyle.Fade(plate.LeadColor, plate.Alpha), outline, 1f);
                x += scale.Round(title.LeadWidth + NameplatePlate.LeadGap);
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

    // The quest's diamond over the name, as the map marks the goal; it does not bob.
    private static void DrawGoalSign(GeometryBatch batch, in NameplatePlate plate)
    {
        float rows = plate.Title is null ? 0f : plate.Bottom - plate.TextBottom + plate.LineHeight + plate.RealmHeight;
        float radius = plate.Scale.Round(NameplatePlate.SignRadius);
        Vector2 centre = new(plate.CentreX, plate.Bottom - rows - plate.Scale.Round(2f) - radius);
        QuestGoalGlyph.Draw(batch, centre, radius, plate.Alpha);
    }

    private static void DrawBar(GeometryBatch batch, in NameplatePlate plate, float top)
    {
        float width = plate.BarWidth;
        float height = plate.BarHeight;
        float x = MathF.Floor(plate.CentreX - (width * 0.5f));
        BarSpec bar = new(new RectangleF(x, top, width, height), plate.Health, plate.Fill)
        {
            Lost = plate.Ghost,
            Rim = plate.Attacking ? UiPalette.DangerBorder : UiPalette.BarRim,
            Alpha = plate.Alpha,
            Quarters = plate.Shows.Bar == PlateBar.Target,
        };
        BarPainter.Draw(batch, in bar, plate.Scale);

        for (int i = 0; i < plate.Shows.Diamonds; i++)
        {
            Vector2 centre = new(x - plate.Scale.Round(6f) - (i * plate.Scale.Round(NameplatePlate.DiamondStep)), top + MathF.Floor(height * 0.5f));
            NameplateStyle.DrawDiamond(batch, centre, plate.Scale.Round(6f), plate.Accent, plate.Alpha, plate.Scale);
        }
    }
}
