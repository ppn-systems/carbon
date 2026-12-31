// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Character.Attributes;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// Every value of the hero once, in three captioned groups. A value one more point would change is green, with a small
/// arrow before the new number.
/// </summary>
internal sealed class CharacterNumbersCard
{
    private static readonly string[] s_captions = ["character.group_survival", "character.group_offense", "character.group_defense"];
    private static readonly ColorRgba s_stripe = new(255, 255, 255, 10);

    private readonly SheetValueTexts _texts = new();

    public static void DrawGeometry(GeometryBatch batch, in CharacterSheetLayout layout)
    {
        for (int group = 0; group < s_captions.Length; group++)
        {
            RectangleF caption = layout.GroupCaption((SheetGroup)group);
            batch.FillRectangle(new RectangleF(caption.X, caption.Bottom - 2f, caption.Width, 1f), UiPalette.Hairline);
        }

        for (int i = 1; i < SheetValues.All.Length; i += 2)
        {
            batch.FillRectangle(layout.ValueRow(i), s_stripe);
        }
    }

    /// <summary>Draws the arrows before the values a point would change, in a skin pass.</summary>
    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, CharacterStatsPreview preview, in CharacterSheetLayout layout)
    {
        ArgumentNullException.ThrowIfNull(preview);
        if (preview.Config is null)
        {
            return;
        }

        _texts.Refresh(preview);
        if (preview.PreviewAttribute is null)
        {
            return;
        }

        for (int i = 0; i < SheetValues.All.Length; i++)
        {
            string value = _texts.Get(i, out bool changes);
            if (!changes)
            {
                continue;
            }

            RectangleF row = layout.ValueRow(i);
            float width = font.MeasureString(value, scale: UiMetrics.BodyScale).Width;
            Vector2 arrow = new(row.Right - UiMetrics.Space1 - width - 8f, row.Y + (row.Height * 0.5f));
            UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.ArrowUp, arrow, UiPalette.SuccessText);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, CharacterStatsPreview preview, in CharacterSheetLayout layout)
    {
        ArgumentNullException.ThrowIfNull(preview);
        if (preview.Config is null)
        {
            RectangleF first = layout.GroupCaption(SheetGroup.Survival);
            SheetText.Draw(spriteBatch, font, GameText.Get("character.syncing"), first.X, first.Y, first.Width, UiPalette.TextMuted);
            return;
        }

        for (int group = 0; group < s_captions.Length; group++)
        {
            RectangleF caption = layout.GroupCaption((SheetGroup)group);
            SheetText.Draw(spriteBatch, font, GameText.Get(s_captions[group]), caption.X, caption.Y + 1f, caption.Width, UiPalette.TextWarm, UiMetrics.CaptionScale);
        }

        for (int i = 0; i < SheetValues.All.Length; i++)
        {
            RectangleF row = layout.ValueRow(i);
            string value = _texts.Get(i, out bool changes);
            float left = row.X + UiMetrics.Space1;
            float start = SheetText.DrawRight(spriteBatch, font, value, row.Right - UiMetrics.Space1, row.Y + 2f, changes ? UiPalette.SuccessText : UiPalette.TextPrimary);
            float room = start - left - (changes ? 16f : UiMetrics.Space1);
            SheetText.Draw(spriteBatch, font, GameText.Get(SheetValues.All[i].LabelKey), left, row.Y + 3f, room, UiPalette.TextMuted, UiMetrics.CaptionScale);
        }
    }
}
