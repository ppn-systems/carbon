// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>Names over loot lying near the player.</summary>
internal static class LootLabelRenderer
{
    private const float LabelRadiusSq = 175f * 175f;

    public static void DrawGeometry(GeometryBatch batch, BitmapFont font, CameraRig2D cameraRig, in RemoteEntityView r, float distSq)
    {
        if (distSq > LabelRadiusSq || string.IsNullOrEmpty(r.Name))
        {
            return;
        }

        Span<char> lootBuf = stackalloc char[128];
        Vector2 lootWorld = r.Position;
        Vector2 lootScreen = cameraRig.Camera.WorldToScreen(in lootWorld);
        ReadOnlySpan<char> lootLabel = FormatLootLabel(in r, lootBuf);
        TextMeasureOutcome lSize = font.MeasureString(lootLabel, TextLayoutOptions.Default, 1f);
        float lpW = lSize.Width + 10f;
        batch.FillRectangle(new RectangleF(MathF.Floor(lootScreen.X - (lpW * 0.5f)), MathF.Floor(lootScreen.Y - 30f), lpW, 18f), new ColorRgba(10, 13, 20, 200));
    }

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, GameFontSet? fontSet, CameraRig2D cameraRig, in RemoteEntityView r, float distSq)
    {
        if (string.IsNullOrEmpty(r.Name) || distSq > LabelRadiusSq)
        {
            return;
        }

        ColorRgba outline = new(10, 12, 18, 255);
        Span<char> lootBuf = stackalloc char[128];
        Vector2 lootWorld = r.Position;
        Vector2 lootScreen = cameraRig.Camera.WorldToScreen(in lootWorld);
        ReadOnlySpan<char> lootLabel = FormatLootLabel(in r, lootBuf);
        BitmapFont lootFont = r.WeaponUpgradeLevel > 0 ? (fontSet?.Arcane ?? font) : font;
        TextMeasureOutcome lSize = lootFont.MeasureString(lootLabel, TextLayoutOptions.Default, 1f);
        ColorRgba lootCol = r.WeaponUpgradeLevel > 0 ? UiPalette.LootEnhancedName : UiPalette.LootName;
        spriteBatch.DrawOutlinedString(lootFont, lootLabel, new Vector2(MathF.Floor(lootScreen.X - (lSize.Width * 0.5f)), MathF.Floor(lootScreen.Y - 29f)), lootCol, outline, 1, 1f);
    }

    private static ReadOnlySpan<char> FormatLootLabel(in RemoteEntityView r, Span<char> buffer)
    {
        if (r.WeaponUpgradeLevel > 0)
        {
            if (buffer.Length > 2 &&
                r.WeaponUpgradeLevel.TryFormat(buffer[1..], out int digits, provider: CultureInfo.InvariantCulture) &&
                1 + digits + 1 + r.Name.Length <= buffer.Length)
            {
                buffer[0] = '+';
                int pos = 1 + digits;
                buffer[pos++] = ' ';
                r.Name.AsSpan().CopyTo(buffer[pos..]);
                return buffer[..(pos + r.Name.Length)];
            }

            return $"+{r.WeaponUpgradeLevel} {r.Name}";
        }

        if (r.LootCount > 1)
        {
            if (r.Name.Length + 2 < buffer.Length)
            {
                r.Name.AsSpan().CopyTo(buffer);
                int pos = r.Name.Length;
                buffer[pos++] = ' ';
                buffer[pos++] = 'x';
                if (r.LootCount.TryFormat(buffer[pos..], out int digits, provider: CultureInfo.InvariantCulture))
                {
                    return buffer[..(pos + digits)];
                }
            }

            return $"{r.Name} x{r.LootCount}";
        }

        return r.Name.AsSpan();
    }
}
