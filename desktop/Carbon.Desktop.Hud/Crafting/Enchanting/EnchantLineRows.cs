// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Economy.Enchanting;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;
using static Carbon.Desktop.Hud.Crafting.Enchanting.EnchantingLayout;

namespace Carbon.Desktop.Hud.Crafting.Enchanting;

/// <summary>The enchant lines of the piece under its stage, one row each, as many as its tier takes.</summary>
internal static class EnchantLineRows
{
    private const float LinePad = 8f;

    /// <summary>Draws the rows, the chosen one marked and a new one alight.</summary>
    public static void DrawSkin(in ForgeFrame frame, EnchantTab tab)
    {
        ForgeContext forge = frame.Forge;
        ItemSlot target = forge.Item;
        int cap = target.IsEmpty ? 0 : forge.Rules.Enchantments.GetMaxLines(forge.Rules.GetItemTier(target.ItemId));
        int count = target.Enchantments.Count;
        for (int i = 0; i < ItemEnchantments.MaxLines && i < Math.Max(cap, count); i++)
        {
            RectangleF row = LineRect(forge.Ox, forge.Oy, i);
            bool chosen = i == tab.SelectedLine && i < count && tab.Action != EnchantAction.Enchant;
            UiRow.Draw(frame.Window.SpriteBatch, frame.Window.Skin, in row, hover: i < count && frame.Window.Mouse is { } over && row.Contains(over), chosen);
            ColorRgba light = tab.Effects.LineLight(i, frame.ReduceFlashes);
            if (light.A > 0)
            {
                frame.Window.Skin.DrawFill(frame.Window.SpriteBatch, in row, light);
            }
        }
    }

    // Name and rank at the left, the effect at the right; on two lines when the two do not fit side by side.
    public static void DrawText(in ForgeFrame frame, in ItemSlot target, EnchantingItemNotes notes)
    {
        ForgeContext forge = frame.Forge;
        BitmapFont font = frame.Window.Font;
        ColorRgba black = UiPalette.TextOutline;
        int cap = forge.Rules.Enchantments.GetMaxLines(forge.Rules.GetItemTier(target.ItemId));
        int count = target.Enchantments.Count;
        float lineHeight = font.LineHeight * UiMetrics.BodyScale;
        for (int i = 0; i < ItemEnchantments.MaxLines && i < Math.Max(cap, count); i++)
        {
            RectangleF row = LineRect(forge.Ox, forge.Oy, i);
            float middle = MathF.Floor(row.Y + ((row.Height - lineHeight) * 0.5f));
            float wide = row.Width - (LinePad * 2f);
            if (i >= count)
            {
                UiText.DrawTruncatedOutlinedString(
                    frame.Window.SpriteBatch, font, GameText.Get("enchanting.empty_line"), new Vector2(row.X + LinePad, middle), wide, UiPalette.TextDisabled, black, UiMetrics.BodyScale);
                continue;
            }

            string name = notes.Names[i];
            string effect = notes.Effects[i];
            float nameWidth = font.MeasureString(name, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
            float effectWidth = font.MeasureString(effect, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
            bool oneLine = nameWidth + effectWidth + UiMetrics.Space3 <= wide;
            ColorRgba rank = EnchantRankColors.Of(target.Enchantments[i].Rank);
            UiText.DrawTruncatedOutlinedString(frame.Window.SpriteBatch, font, name, new Vector2(row.X + LinePad, oneLine ? middle : row.Y + 1f), wide, rank, black, UiMetrics.BodyScale);
            Vector2 at = oneLine
                ? new Vector2(MathF.Floor(row.Right - LinePad - effectWidth), middle)
                : new Vector2(row.X + LinePad, row.Y + 17f);
            UiText.DrawTruncatedOutlinedString(frame.Window.SpriteBatch, font, effect, at, wide, UiPalette.TextPrimary, black, UiMetrics.BodyScale);
        }
    }
}
