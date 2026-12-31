// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Crafting.Recipes;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Economy.Enchanting;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using static Carbon.Desktop.Hud.Crafting.Enchanting.EnchantingLayout;
using static Carbon.Desktop.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting.Enchanting;

/// <summary>
/// Draws the enchant tab: the piece large on its stage inside the rune circle, its tier and budgets with the scrolls as
/// cells beside it, one row per line under it and the button that says its price, with why it is off beside it.
/// </summary>
internal sealed class EnchantingView
{
    private const float ItemSize = 96f;

    private readonly ThingStage _stage = new();
    private readonly EnchantingItemNotes _notes = new();
    private readonly CachedText _name = new();
    private readonly CachedText _tooWeak = new();
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldEconomyView _economy;
    private ItemIdentity _shown;

    public EnchantingView(IWorldInventoryView inventory, IWorldEconomyView economy)
    {
        _inventory = inventory;
        _economy = economy;
    }

    /// <summary>Lets the stage know when the piece on it is another, or changed.</summary>
    public void Follow(in ForgeContext context)
    {
        ItemSlot item = context.Item;
        ItemIdentity identity = ItemIdentity.Of(in item);
        if (identity != _shown)
        {
            _shown = identity;
            _stage.Arrive((float)context.Now);
        }
    }

    public void DrawSkin(in ForgeFrame frame, EnchantTab tab)
    {
        ForgeContext forge = frame.Forge;
        RectangleF stage = GetStageRect(forge.Ox, forge.Oy);
        ThingStage.DrawWell(frame.Window.SpriteBatch, frame.Window.Skin, in stage);
        EnchantLineRows.DrawSkin(in frame, tab);

        for (int i = 0; i < ChoiceCount; i++)
        {
            RectangleF cell = ChoiceRect(forge.Ox, forge.Oy, i);
            ItemCellState state = ChoiceState(in forge, i) with { Hover = frame.Window.Mouse is { } m && cell.Contains(m), Chosen = i == tab.Choice };
            ItemCell.Draw(frame.Window.SpriteBatch, frame.Window.Skin, in cell, in state);
        }

        RectangleF button = Button(in frame, tab);
        UiButton.Draw(frame.Window.SpriteBatch, frame.Window.Skin, in button, UiButtonKind.Primary, State(in frame, tab, in button));
    }

    public void DrawGeometry(in ForgeFrame frame, EnchantTab tab)
    {
        ForgeContext forge = frame.Forge;
        ItemSlot target = forge.Item;
        RectangleF stage = GetStageRect(forge.Ox, forge.Oy);
        Vector2 center = Center(in stage);
        EnchantGlow glow = forge.Rules.Enchantments.GetGlow(target.Enchantments);
        tab.Effects.DrawGeometry(frame.Window.Geometry, center, in glow, frame.Sheen, frame.Window.ReduceMotion);
        if (!target.IsEmpty)
        {
            _stage.DrawThing(
                frame.Window.Geometry,
                frame.Window.Art,
                ItemCellState.Of(forge.Rules, in target),
                in stage,
                center,
                ItemSize,
                (float)forge.Now,
                new ThingStageStyle(frame.Window.Quality, frame.Sheen, frame.Window.ReduceMotion, frame.ReduceFlashes));
        }

        for (int i = 0; i < ChoiceCount; i++)
        {
            ItemCell.DrawIcon(frame.Window.Geometry, frame.Window.Art, ChoiceRect(forge.Ox, forge.Oy, i), ChoiceState(in forge, i), frame.Window.AnimTime, frame.Sheen);
        }
    }

    /// <summary>Writes the scrolls' amounts, which have a font of their own.</summary>
    public static void DrawCellText(in ForgeFrame frame)
    {
        ForgeContext forge = frame.Forge;
        for (int i = 0; i < ChoiceCount; i++)
        {
            ItemCell.DrawText(frame.Window.SpriteBatch, frame.Window.Skin, frame.Window.Fonts, ChoiceRect(forge.Ox, forge.Oy, i), ChoiceState(in forge, i));
        }
    }

    public void DrawText(in ForgeFrame frame, UiGlyphQueue signs, EnchantTab tab)
    {
        ForgeContext forge = frame.Forge;
        ItemSlot target = forge.Item;
        if (target.IsEmpty)
        {
            _ = TwoLineText.Draw(
                frame.Window.SpriteBatch,
                frame.Window.Font,
                GameText.Get("forge.no_gear"),
                GetNoteRect(forge.Ox, forge.Oy, 0f, 40f),
                UiPalette.TextMuted,
                scale: UiMetrics.BodyScale);
        }
        else
        {
            this.DrawInfo(in frame, in target);
            EnchantLineRows.DrawText(in frame, in target, _notes);
        }

        this.DrawFoot(in frame, signs, tab, in target);
    }

    /// <summary>Gets the scroll under <paramref name="mouse"/>, for its card.</summary>
    public static bool TryHover(Vector2 mouse, in ForgeContext context, out ItemSlot item, out RectangleF anchor)
    {
        for (int i = 0; i < ChoiceCount; i++)
        {
            anchor = ChoiceRect(context.Ox, context.Oy, i);
            if (anchor.Contains(mouse))
            {
                uint scroll = EnchantPlanner.ScrollOf(context.Rules.Enchantments, i);
                item = scroll == 0U ? ItemSlot.Empty : ForgeHover.Stack(context.Rules, scroll);
                return scroll != 0U;
            }
        }

        item = ItemSlot.Empty;
        anchor = default;
        return false;
    }

    // A scroll not carried, or too weak for the item, is dim.
    private static ItemCellState ChoiceState(in ForgeContext forge, int choice)
    {
        ItemSlot target = forge.Item;
        uint scroll = EnchantPlanner.ScrollOf(forge.Rules.Enchantments, choice);
        int carried = EnchantPlanner.Carried(forge.Slots, scroll);
        return ItemCellState.OfStack(forge.Rules, scroll, carried) with
        {
            Refused = carried == 0 || (choice <= 2 && !target.IsEmpty && !forge.Rules.Enchantments.Scrolls.ScrollReachesTier(scroll, forge.Rules.GetItemTier(target.ItemId))),
        };
    }

    private static RectangleF Button(in ForgeFrame frame, EnchantTab tab)
    {
        RectangleF button = GetForgeButtonRect(frame.Forge.Ox, frame.Forge.Oy);
        return button with { X = button.X + tab.Effects.Shake(frame.Window.ReduceMotion) };
    }

    private static UiButtonState State(in ForgeFrame frame, EnchantTab tab, in RectangleF button) =>
        UiButton.Resolve(in button, frame.Window.Mouse, frame.PointerDown, tab.CanAct(frame.Forge));

    private void DrawInfo(in ForgeFrame frame, in ItemSlot target)
    {
        ForgeContext forge = frame.Forge;
        _notes.Read(forge.Rules, in target);
        string name = _inventory.Items.GetDisplayName(target.ItemId);
        if (target.UpgradeLevel > 0)
        {
            name = _name.Format("inventory.enhanced_name", new TextArg("name", name), new TextArg("level", target.UpgradeLevel));
        }

        _ = TwoLineText.Draw(frame.Window.SpriteBatch, frame.Window.Font, name, GetNoteRect(forge.Ox, forge.Oy, 0f, 40f), UiPalette.TextPrimary, scale: UiMetrics.BodyScale);
        Caption(in frame, _notes.Head, 44f, UiPalette.TextWarm);
        for (int i = 0; i < _notes.Budgets.Length; i++)
        {
            Caption(in frame, _notes.Budgets[i], 62f + (i * 16f), UiPalette.TextMuted);
        }

        _ = TwoLineText.Draw(frame.Window.SpriteBatch, frame.Window.Font, _notes.Pool, GetNoteRect(forge.Ox, forge.Oy, 116f, 30f), UiPalette.TextMuted);
    }

    private static void Caption(in ForgeFrame frame, string text, float top, ColorRgba color)
    {
        RectangleF line = GetNoteRect(frame.Forge.Ox, frame.Forge.Oy, top, 16f);
        UiText.DrawTruncatedOutlinedString(
            frame.Window.SpriteBatch, frame.Window.Font, text, new Vector2(line.X, line.Y), line.Width, color, UiPalette.TextOutline, UiMetrics.CaptionScale);
    }

    private void DrawFoot(in ForgeFrame frame, UiGlyphQueue signs, EnchantTab tab, in ItemSlot target)
    {
        ForgeContext forge = frame.Forge;
        string? reason = target.IsEmpty ? null : tab.Reason(in forge);
        if (reason is not null)
        {
            string words = reason == "enchanting.scroll.too_weak"
                ? _tooWeak.Format(reason, new TextArg("tier", forge.Rules.GetItemTier(target.ItemId)))
                : GameText.Get(reason);
            _ = TwoLineText.Draw(frame.Window.SpriteBatch, frame.Window.Font, words, GetReasonRect(forge.Ox, forge.Oy), UiPalette.DangerText, centered: true);
        }

        long price = EnchantPlanner.Price(forge.Rules, in target, tab.Action);
        RectangleF button = Button(in frame, tab);
        PriceLabel.Draw(
            frame.Window.SpriteBatch,
            signs,
            frame.Window.Skin,
            frame.Window.Font,
            GameText.Get(tab.Action switch
            {
                EnchantAction.Cleanse => "enchanting.button.cleanse",
                EnchantAction.Reroll => "enchanting.button.reroll",
                EnchantAction.Enchant => "enchanting.button.enchant",
                _ => "enchanting.button.enchant",
            }),
            price,
            _economy.LocalPlayerGold >= price,
            in button,
            State(in frame, tab, in button));
    }
}
