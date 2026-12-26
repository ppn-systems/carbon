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
internal sealed class NameplateRenderer
{
    /// <summary>Gets the placing of the plates; lay out before the draw calls.</summary>
    public NameplateLayout Placed { get; } = new();

    public void DrawGeometry(GeometryBatch batch, float animTime, bool reduceFlashes)
    {
        ReadOnlySpan<NameplatePlate> plates = this.Placed.Plates;
        for (int i = 0; i < plates.Length; i++)
        {
            ref readonly NameplatePlate plate = ref plates[i];
            if (plate.Alpha <= 0f)
            {
                continue;
            }

            if (plate.Tier == NameplateTier.Pip)
            {
                NameplateStyle.DrawDiamond(batch, new Vector2(plate.CentreX, plate.Bottom - 4f), NameplatePlate.PipSize, plate.Accent, plate.Alpha);
                continue;
            }

            float barTop = plate.Bottom - 1f - plate.BarHeight;
            if (plate.BarWidth > 0f)
            {
                DrawBar(batch, in plate, barTop, animTime, reduceFlashes);
            }

            if (plate.Title is not null && plate.NameFont is not null)
            {
                RectangleF quad = plate.TextQuad;
                NameplateStyle.DrawSoftQuad(batch, in quad, plate.Alpha);
            }
        }
    }

    public void DrawText(SpriteBatch spriteBatch)
    {
        ReadOnlySpan<NameplatePlate> plates = this.Placed.Plates;
        for (int i = 0; i < plates.Length; i++)
        {
            ref readonly NameplatePlate plate = ref plates[i];
            if (plate.Alpha <= 0f || plate.Title is not { } title || plate.NameFont is not { } nameFont)
            {
                continue;
            }

            float nameY = plate.TextBottom - title.LineHeight;
            float x = MathF.Floor(plate.CentreX - (plate.NameRowWidth * 0.5f));
            ColorRgba outline = NameplateStyle.Fade(UiPalette.TextOutline, plate.Alpha);
            if (title.Level.Length > 0 && plate.Tier == NameplateTier.Full)
            {
                spriteBatch.DrawOutlinedString(nameFont, title.Level, new Vector2(x, nameY), NameplateStyle.Fade(plate.LevelColor, plate.Alpha), outline, 1, 1f);
                x += MathF.Floor(title.LevelWidth + NameplatePlate.LevelGap);
            }
            else
            {
                x = MathF.Floor(plate.CentreX - (title.NameWidth * 0.5f));
            }

            spriteBatch.DrawOutlinedString(nameFont, title.Name, new Vector2(x, nameY), NameplateStyle.Fade(plate.NameColor, plate.Alpha), outline, 1, 1f);
            if (title.Realm.Length > 0 && plate.RealmFont is { } realmFont)
            {
                Vector2 realmPos = new(MathF.Floor(plate.CentreX - (title.RealmWidth * 0.5f)), nameY - title.RealmHeight);
                spriteBatch.DrawOutlinedString(realmFont, title.Realm, realmPos, NameplateStyle.Fade(plate.RealmColor, plate.Alpha), outline, 1, 1f);
            }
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

        batch.FillRectangle(new RectangleF(x - 1f, top - 1f, width + 2f, height + 2f), NameplateStyle.Fade(border, alpha));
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
            batch.FillRectangle(new RectangleF(x, top, fill, 2f), NameplateStyle.Fade(new ColorRgba(255, 255, 255, 85), alpha));
        }

        if (plate.Tier == NameplateTier.Full)
        {
            for (int segment = 1; segment <= 3; segment++)
            {
                float tick = MathF.Floor(x + (width * segment * 0.25f));
                batch.FillRectangle(new RectangleF(tick, top, 1f, height), NameplateStyle.Fade(new ColorRgba(8, 12, 20, 150), alpha));
            }
        }

        for (int i = 0; i < plate.Diamonds; i++)
        {
            Vector2 centre = new(x - 6f - (i * NameplatePlate.DiamondStep), top + MathF.Floor(height * 0.5f));
            NameplateStyle.DrawDiamond(batch, centre, 6f, plate.Accent, alpha);
        }
    }
}
