// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using static Carbon.Desktop.Hud.Crafting.EnchantingLayout;
using static Carbon.Desktop.Hud.Crafting.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// Draws the enchant tab: the item on its stage with its tier and budgets beside it, one row per line with its effect,
/// the scrolls as cells and the button that says its price, with why it is off beside it.
/// </summary>
internal sealed class EnchantingView
{
    private const float ItemSize = 52f;
    private const float LinePad = 8f;

    private readonly EnchantingPanel _panel;
    private readonly EnchantingItemNotes _notes = new();
    private readonly CachedText _name = new();
    private readonly CachedText _tooWeak = new();
    private float _time;

    public EnchantingView(EnchantingPanel panel) => _panel = panel;

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        in ItemSlot target,
        float ox,
        float oy,
        Vector2? mouse,
        bool pointerDown,
        bool reduceMotion,
        bool reduceFlashes)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(inventory);
        ItemRules rules = inventory.Items.Rules;
        UiSurface.DrawCard(spriteBatch, skin, GetStageRect(ox, oy));
        int cap = target.IsEmpty ? 0 : rules.Enchantments.GetMaxLines(rules.GetItemTier(target.ItemId));
        int count = target.Enchantments.Count;
        for (int i = 0; i < ItemEnchantments.MaxLines && i < Math.Max(cap, count); i++)
        {
            RectangleF row = LineRect(ox, oy, i);
            bool chosen = i == _panel.SelectedLine && i < count && _panel.Action != EnchantAction.Enchant;
            UiRow.Draw(spriteBatch, skin, in row, hover: i < count && mouse is { } over && row.Contains(over), chosen);
            ColorRgba light = _panel.Effects.LineLight(i, reduceFlashes);
            if (light.A > 0)
            {
                skin.DrawFill(spriteBatch, in row, light);
            }
        }

        for (int i = 0; i < ChoiceCount; i++)
        {
            RectangleF cell = ChoiceRect(ox, oy, i);
            ItemCell.Draw(spriteBatch, skin, in cell, ChoiceState(inventory, in target, i) with { Hover = mouse is { } m && cell.Contains(m), Chosen = i == _panel.Choice });
        }

        RectangleF button = this.Button(ox, oy, reduceMotion);
        UiButton.Draw(spriteBatch, skin, in button, UiButtonKind.Primary, UiButton.Resolve(in button, mouse, pointerDown, _panel.CanAct(inventory, economy, in target)));
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldInventoryView inventory,
        IVectorArtLibrary? art,
        in ItemSlot target,
        float ox,
        float oy,
        float time,
        GraphicsQuality quality,
        bool reduceMotion)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(inventory);
        _time = time;
        ItemRules rules = inventory.Items.Rules;
        RectangleF stage = GetStageRect(ox, oy);
        Vector2 center = Center(in stage);
        EnchantGlow glow = rules.Enchantments.GetGlow(target.Enchantments);
        _panel.Effects.DrawGeometry(batch, center, in glow, quality, reduceMotion);
        if (!target.IsEmpty && art is not null && art.TryGetItem(target.ItemId, out CompiledItemVectorArt? itemArt))
        {
            GearIcon.Draw(batch, itemArt, center, ItemSize, target.UpgradeLevel, glow, _time, quality);
        }

        for (int i = 0; i < ChoiceCount; i++)
        {
            ItemCell.DrawIcon(batch, art, ChoiceRect(ox, oy, i), ChoiceState(inventory, in target, i), time, quality);
        }
    }

    /// <summary>Writes the scrolls' amounts, which have a font of their own: the window writes them before its words.</summary>
    public static void DrawCellText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, IWorldInventoryView inventory, in ItemSlot target, float ox, float oy)
    {
        for (int i = 0; i < ChoiceCount; i++)
        {
            ItemCell.DrawText(spriteBatch, skin, fonts, ChoiceRect(ox, oy, i), ChoiceState(inventory, in target, i));
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        UiGlyphQueue signs,
        NineSliceUiSkin skin,
        BitmapFont font,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        in ItemSlot target,
        float ox,
        float oy,
        Vector2? mouse,
        bool pointerDown,
        bool reduceMotion)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(economy);
        ItemRules rules = inventory.Items.Rules;
        float top = GetStageRect(ox, oy).Y;
        if (target.IsEmpty)
        {
            _ = TwoLineText.Draw(spriteBatch, font, GameText.Get("forge.no_gear"), new RectangleF(ox + InfoX, top, InfoWidth, 40f), UiPalette.TextMuted, scale: UiMetrics.BodyScale);
        }
        else
        {
            this.DrawInfo(spriteBatch, font, inventory, in target, ox, top);
            this.DrawLines(spriteBatch, font, rules, in target, ox, oy);
        }

        this.DrawFoot(spriteBatch, signs, skin, font, inventory, economy, in target, ox, oy, mouse, pointerDown, reduceMotion);
    }

    /// <summary>Gets the scroll under <paramref name="mouse"/>, for its card.</summary>
    public static bool TryGetHovered(Vector2 mouse, ItemRules rules, float ox, float oy, out uint itemId, out RectangleF anchor)
    {
        ArgumentNullException.ThrowIfNull(rules);
        for (int i = 0; i < ChoiceCount; i++)
        {
            anchor = ChoiceRect(ox, oy, i);
            if (anchor.Contains(mouse))
            {
                itemId = EnchantingPanel.ChoiceScroll(rules.Enchantments, i);
                return itemId != 0U;
            }
        }

        itemId = 0U;
        anchor = default;
        return false;
    }

    // A scroll not carried, or too weak for the item, is dim.
    private static ItemCellState ChoiceState(IWorldInventoryView inventory, in ItemSlot target, int choice)
    {
        ItemRules rules = inventory.Items.Rules;
        uint scroll = EnchantingPanel.ChoiceScroll(rules.Enchantments, choice);
        int carried = EnchantingPanel.Carried(inventory, scroll);
        return ItemCellState.OfStack(rules, scroll, carried) with
        {
            Refused = carried == 0 || (choice <= 2 && !target.IsEmpty && !rules.Enchantments.ScrollReachesTier(scroll, rules.GetItemTier(target.ItemId))),
        };
    }

    private RectangleF Button(float ox, float oy, bool reduceMotion)
    {
        RectangleF button = GetForgeButtonRect(ox, oy);
        return button with { X = button.X + _panel.Effects.Shake(reduceMotion) };
    }

    private void DrawInfo(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, in ItemSlot target, float ox, float top)
    {
        ColorRgba black = UiPalette.TextOutline;
        _notes.Read(inventory.Items.Rules, in target);
        string name = inventory.Items.GetDisplayName(target.ItemId);
        if (target.UpgradeLevel > 0)
        {
            name = _name.Format("inventory.enhanced_name", new TextArg("name", name), new TextArg("level", target.UpgradeLevel));
        }

        _ = TwoLineText.Draw(spriteBatch, font, name, new RectangleF(ox + InfoX, top, InfoWidth, 40f), UiPalette.TextPrimary, scale: UiMetrics.BodyScale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _notes.Head, new Vector2(ox + InfoX, top + 46f), InfoWidth, UiPalette.TextWarm, black, UiMetrics.CaptionScale);
        for (int i = 0; i < _notes.Budgets.Length; i++)
        {
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _notes.Budgets[i], new Vector2(ox + InfoX, top + 66f + (i * 16f)), InfoWidth, UiPalette.TextMuted, black, UiMetrics.CaptionScale);
        }

        _ = TwoLineText.Draw(spriteBatch, font, _notes.Pool, new RectangleF(ox + InfoX, top + 116f, InfoWidth, 30f), UiPalette.TextMuted);
    }

    // Name and rank at the left, the effect at the right; on two lines when the two do not fit side by side.
    private void DrawLines(SpriteBatch spriteBatch, BitmapFont font, ItemRules rules, in ItemSlot target, float ox, float oy)
    {
        ColorRgba black = UiPalette.TextOutline;
        int cap = rules.Enchantments.GetMaxLines(rules.GetItemTier(target.ItemId));
        int count = target.Enchantments.Count;
        float lineHeight = font.LineHeight * UiMetrics.BodyScale;
        for (int i = 0; i < ItemEnchantments.MaxLines && i < Math.Max(cap, count); i++)
        {
            RectangleF row = LineRect(ox, oy, i);
            float middle = MathF.Floor(row.Y + ((row.Height - lineHeight) * 0.5f));
            float wide = row.Width - (LinePad * 2f);
            if (i >= count)
            {
                NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, GameText.Get("enchanting.empty_line"), new Vector2(row.X + LinePad, middle), wide, UiPalette.TextDisabled, black, UiMetrics.BodyScale);
                continue;
            }

            string name = _notes.Names[i];
            string effect = _notes.Effects[i];
            float nameWidth = font.MeasureString(name, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
            float effectWidth = font.MeasureString(effect, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
            bool oneLine = nameWidth + effectWidth + UiMetrics.Space3 <= wide;
            ColorRgba rank = EnchantRankColors.Of(target.Enchantments[i].Rank);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, name, new Vector2(row.X + LinePad, oneLine ? middle : row.Y + 2f), wide, rank, black, UiMetrics.BodyScale);
            Vector2 at = oneLine
                ? new Vector2(MathF.Floor(row.Right - LinePad - effectWidth), middle)
                : new Vector2(row.X + LinePad, row.Y + 18f);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, effect, at, wide, UiPalette.TextPrimary, black, UiMetrics.BodyScale);
        }
    }

    private void DrawFoot(
        SpriteBatch spriteBatch,
        UiGlyphQueue signs,
        NineSliceUiSkin skin,
        BitmapFont font,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        in ItemSlot target,
        float ox,
        float oy,
        Vector2? mouse,
        bool pointerDown,
        bool reduceMotion)
    {
        ItemRules rules = inventory.Items.Rules;
        string? reason = target.IsEmpty ? null : _panel.Reason(inventory, economy, in target);
        if (reason is not null)
        {
            string words = reason == "enchanting.scroll.too_weak"
                ? _tooWeak.Format(reason, new TextArg("tier", rules.GetItemTier(target.ItemId)))
                : GameText.Get(reason);
            _ = TwoLineText.Draw(spriteBatch, font, words, GetReasonRect(ox, oy), UiPalette.DangerText, centered: true);
        }

        long price = _panel.Price(rules, in target);
        RectangleF button = this.Button(ox, oy, reduceMotion);
        PriceLabel.Draw(
            spriteBatch,
            signs,
            skin,
            font,
            GameText.Get(_panel.Action switch
            {
                EnchantAction.Cleanse => "enchanting.button.cleanse",
                EnchantAction.Reroll => "enchanting.button.reroll",
                EnchantAction.Enchant => "enchanting.button.enchant",
                _ => "enchanting.button.enchant",
            }),
            price,
            economy.LocalPlayerGold >= price,
            in button,
            UiButton.Resolve(in button, mouse, pointerDown, _panel.CanAct(inventory, economy, in target)));
    }
}
