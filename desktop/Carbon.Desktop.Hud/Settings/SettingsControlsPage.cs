// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Controls reference tab page of <see cref="SettingsModalWidget"/>: two framed keycap + action columns.
/// </summary>
internal static class SettingsControlsPage
{
    internal static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, float ox, float oy)
    {
        skin.DrawCard(spriteBatch, new RectangleF(ox + 10f, oy + 52f, ControlsPanelW - 20f, ControlsCardHeight), UiPalette.BorderSubtle, bodyAlpha: 215);
        DrawKeycapColumn(spriteBatch, skin, ox + 28f, oy, 112f, ControlBindings.Gameplay.Length);
        DrawKeycapColumn(spriteBatch, skin, ox + 344f, oy, 68f, ControlBindings.Menus.Length);
    }

    internal static void DrawText(SpriteBatch spriteBatch, BitmapFont font, float ox, float oy, ColorRgba outline)
    {
        spriteBatch.DrawOutlinedString(font, GameText.Get("settings.section.combat"), new Vector2(ox + 28f, oy + 64f), UiPalette.TextWarm, outline, 1, 1f);
        spriteBatch.DrawOutlinedString(font, GameText.Get("settings.section.menus"), new Vector2(ox + 344f, oy + 64f), UiPalette.TextWarm, outline, 1, 1f);

        DrawControlColumnText(spriteBatch, font, outline, ox + 28f, oy, 112f, 180f, ControlBindings.Gameplay);
        DrawControlColumnText(spriteBatch, font, outline, ox + 344f, oy, 68f, 204f, ControlBindings.Menus);
    }

    private static void DrawKeycapColumn(SpriteBatch spriteBatch, NineSliceUiSkin skin, float colX, float oy, float keyW, int rowCount)
    {
        float step = rowCount > 12 ? 28f : ControlsRowStep;
        float capH = rowCount > 12 ? 22f : 24f;
        for (int i = 0; i < rowCount; i++)
        {
            RectangleF cap = new(colX, oy + ControlsFirstRowY + (i * step), keyW, capH);
            skin.DrawInset(spriteBatch, in cap, UiPalette.SlotFill, UiPalette.BorderSubtle);
        }
    }

    private static void DrawControlColumnText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ColorRgba outline,
        float colX,
        float oy,
        float keyW,
        float actionW,
        ReadOnlySpan<ControlBinding> rows)
    {
        float actionX = colX + keyW + 10f;
        float step = rows.Length > 12 ? 28f : ControlsRowStep;
        float capH = rows.Length > 12 ? 22f : 24f;
        Span<char> scratch = stackalloc char[256];
        for (int i = 0; i < rows.Length; i++)
        {
            float y = oy + ControlsFirstRowY + (i * step);
            RectangleF cap = new(colX, y, keyW, capH);
            NineSliceUiSkin.DrawCenteredTruncatedText(
                spriteBatch,
                font,
                GameText.Get(rows[i].KeyLabel),
                in cap,
                keyW - 8f,
                UiPalette.TextWarm,
                outline,
                0.90f);

            ReadOnlySpan<char> actionText = NineSliceUiSkin.TruncateToWidth(font, GameText.Get(rows[i].ActionLabel).AsSpan(), actionW, scratch, out TextMeasureOutcome actionMeasure, 1f);
            spriteBatch.DrawOutlinedString(
                font,
                actionText,
                new Vector2(actionX, y + MathF.Floor((24f - actionMeasure.Height) * 0.5f)),
                UiPalette.TextPrimary,
                outline,
                1,
                1f);
        }
    }
}
