// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Rendering.Hud.Crafting;

/// <summary>
/// The Enchant tab of the forge window (ADR-052): the selected item's lines, line cap, next gold cost, category budgets
/// and how many enchants can still roll; a scroll picker (Minor, Greater, Ancient, Cleanse, Reroll) and the action
/// button; and a pixel rune effect while the server weaves and when its result arrives. Draws only the right-hand card;
/// the forge window draws the gear list. The server validates, spends and rolls everything.
/// </summary>
internal sealed class EnchantingPanel
{
    /// <summary>Number of scroll choices.</summary>
    internal const int ChoiceCount = 5;

    private const float ResultSeconds = 1.6f;
    private const float PendingTimeout = 5f;
    private const float LineRowY = 200f;
    private const float LineRowH = 24f;
    private const float ChoiceY = 352f;
    private const float ChoiceH = 40f;

    private static readonly string[] s_choiceKeys =
        ["enchanting.scroll.minor", "enchanting.scroll.greater", "enchanting.scroll.ancient", "enchanting.scroll.cleansing", "enchanting.scroll.reroll"];

    private int _choice;
    private int _selectedLine = -1;
    private uint _seenSerial;
    private bool _serialSeeded;
    private float _pendingTimer;
    private float _resultTimer;
    private float _time;
    private EnchantResultView _result;

    /// <summary>Gets a value indicating whether a request is waiting for the server.</summary>
    public bool IsPending => _pendingTimer > 0f;

    /// <summary>Gets the picked scroll choice (0 Minor, 1 Greater, 2 Ancient, 3 Cleanse, 4 Reroll).</summary>
    public int Choice => _choice;

    /// <summary>Gets the line picked for a cleanse or reroll (<c>-1</c> = none).</summary>
    public int SelectedLine => _selectedLine;

    /// <summary>Gets the action the picked scroll performs.</summary>
    public EnchantAction Action => _choice switch
    {
        3 => EnchantAction.Cleanse,
        4 => EnchantAction.Reroll,
        _ => EnchantAction.Enchant,
    };

    /// <summary>Advances the effects and picks up a new server result.</summary>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="economy">Economy view (result serial).</param>
    public void Update(float dt, IWorldEconomyView economy)
    {
        ArgumentNullException.ThrowIfNull(economy);
        _time += dt;
        uint serial = economy.EnchantResultSerial;
        if (!_serialSeeded)
        {
            _seenSerial = serial;
            _serialSeeded = true;
        }

        if (serial != _seenSerial)
        {
            _seenSerial = serial;
            _result = economy.LastEnchantResult;
            _resultTimer = ResultSeconds;
            _pendingTimer = 0f;
            if (_result.Succeeded && _result.Action == EnchantAction.Cleanse)
            {
                _selectedLine = -1;
            }
        }

        _pendingTimer = MathF.Max(0f, _pendingTimer - dt);
        _resultTimer = MathF.Max(0f, _resultTimer - dt);
    }

    /// <summary>Marks a request as sent (the rune circle spins until the result arrives).</summary>
    public void BeginPending() => _pendingTimer = PendingTimeout;

    /// <summary>Shows a result without a server, for screenshot previews.</summary>
    /// <param name="result">The result to show.</param>
    public void Preview(EnchantResultView result)
    {
        _result = result;
        _resultTimer = ResultSeconds * 0.55f;
    }

    /// <summary>Picks scroll choice <paramref name="choice"/>.</summary>
    /// <param name="choice">Choice index.</param>
    public void Pick(int choice) => _choice = Math.Clamp(choice, 0, ChoiceCount - 1);

    /// <summary>Gets the scroll item of the picked choice.</summary>
    /// <param name="rules">Item rules.</param>
    /// <returns>The scroll item id (0 when the config has none).</returns>
    public uint ResolveScroll(ItemRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return ChoiceScroll(rules.Enchantments, _choice);
    }

    /// <summary>
    /// Handles a click inside the right-hand card: a scroll choice or a line pick is consumed; the action button returns
    /// <see langword="true"/> in <paramref name="submit"/> when the picked action can run on the selected item.
    /// </summary>
    /// <param name="mousePos">Canvas mouse position.</param>
    /// <param name="ox">Window origin X.</param>
    /// <param name="oy">Window origin Y.</param>
    /// <param name="world">World view.</param>
    /// <param name="target">Selected item.</param>
    /// <param name="submit">Whether the action button was pressed on a valid action.</param>
    /// <returns>Whether the click was consumed.</returns>
    public bool HandleClick(Vector2 mousePos, float ox, float oy, IWorldReadModel world, in ItemSlot target, out bool submit)
    {
        ArgumentNullException.ThrowIfNull(world);
        submit = false;
        for (int i = 0; i < ChoiceCount; i++)
        {
            if (ChoiceRect(ox, oy, i).Contains(mousePos))
            {
                this.Pick(i);
                return true;
            }
        }

        int lines = target.Enchantments.Count;
        for (int i = 0; i < ItemEnchantments.MaxLines; i++)
        {
            if (LineRect(ox, oy, i).Contains(mousePos))
            {
                _selectedLine = i < lines ? i : -1;
                return true;
            }
        }

        if (ForgeAnvilLayout.GetForgeButtonRect(ox, oy).Contains(mousePos))
        {
            submit = !this.IsPending && this.CanSubmit(world, world, in target);
            return true;
        }

        return false;
    }

    /// <summary>Gets whether the picked action can run on <paramref name="target"/> (the server re-checks).</summary>
    /// <param name="inventory">Inventory view.</param>
    /// <param name="economy">Economy view.</param>
    /// <param name="target">Selected item.</param>
    /// <returns><see langword="true"/> when every local check passes.</returns>
    public bool CanSubmit(IWorldInventoryView inventory, IWorldEconomyView economy, in ItemSlot target)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(economy);
        ItemRules rules = inventory.Items.Rules;
        if (target.IsEmpty || !rules.Items.TryGet(target.ItemId, out ItemArchetype? item) || !economy.IsNearForgeStation())
        {
            return false;
        }

        EnchantmentCatalog catalog = rules.Enchantments;
        uint scroll = this.ResolveScroll(rules);
        if (scroll == 0U || CountItem(inventory, scroll) < 1)
        {
            return false;
        }

        int tier = rules.GetItemTier(target.ItemId);
        ItemEnchantments lines = target.Enchantments;
        if (this.Action != EnchantAction.Enchant)
        {
            return _selectedLine >= 0 && _selectedLine < lines.Count && economy.LocalPlayerGold >= catalog.GetServiceGold(tier);
        }

        return catalog.ScrollReachesTier(scroll, tier) &&
            lines.Count < catalog.GetMaxLines(tier) &&
            catalog.PoolWeight(item, tier, in lines) > 0 &&
            economy.LocalPlayerGold >= catalog.GetEnchantGold(tier, lines.AppliedCount);
    }

    /// <summary>Draws the card's buttons and line rows (skin pass).</summary>
    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldInventoryView inventory, IWorldEconomyView economy, in ItemSlot target, float ox, float oy, Vector2? mouse)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(inventory);
        RectangleF stage = ForgeAnvilLayout.GetStageRect(ox, oy);
        skin.DrawSlot(spriteBatch, in stage, new ColorRgba(22, 18, 40, 240), new ColorRgba(109, 40, 217, 255));

        ItemRules rules = inventory.Items.Rules;
        int tier = rules.GetItemTier(target.ItemId);
        int cap = target.IsEmpty ? 0 : rules.Enchantments.GetMaxLines(tier);
        int count = target.Enchantments.Count;
        for (int i = 0; i < ItemEnchantments.MaxLines; i++)
        {
            RectangleF row = LineRect(ox, oy, i);
            bool selected = i == _selectedLine && i < count && this.Action != EnchantAction.Enchant;
            ColorRgba fill = i < count ? UiPalette.SlotFill : i < cap ? new ColorRgba(16, 18, 26, 220) : new ColorRgba(10, 10, 14, 200);
            skin.DrawSlot(spriteBatch, in row, selected ? UiPalette.SlotSelectedFill : fill, selected ? UiPalette.BorderActive : UiPalette.BorderSubtle);
        }

        for (int i = 0; i < ChoiceCount; i++)
        {
            RectangleF btn = ChoiceRect(ox, oy, i);
            bool picked = i == _choice;
            bool owned = CountItem(inventory, ChoiceScroll(rules.Enchantments, i)) > 0;
            skin.DrawButton(
                spriteBatch,
                in btn,
                picked ? new ColorRgba(52, 36, 92, 245) : UiPalette.SlotFill,
                picked && owned ? new ColorRgba(167, 139, 250, 255) : UiPalette.BorderSubtle);
        }

        RectangleF action = ForgeAnvilLayout.GetForgeButtonRect(ox, oy);
        bool can = !this.IsPending && this.CanSubmit(inventory, economy, in target);
        bool hover = mouse.HasValue && action.Contains(mouse.Value);
        skin.DrawButton(
            spriteBatch,
            in action,
            can ? (hover ? new ColorRgba(92, 64, 150, 245) : new ColorRgba(66, 44, 112, 240)) : UiPalette.SlotFill,
            can ? new ColorRgba(196, 181, 253, 255) : UiPalette.BorderSubtle);
    }

    /// <summary>Draws the item, its glint, the rune circle and the scroll icons (geometry pass).</summary>
    public void DrawGeometry(GeometryBatch batch, IWorldInventoryView inventory, IVectorArtStore? art, in ItemSlot target, float ox, float oy, GraphicsQuality quality)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(inventory);
        RectangleF stage = ForgeAnvilLayout.GetStageRect(ox, oy);
        Vector2 center = new(stage.X + (stage.Width * 0.5f), stage.Y + (stage.Height * 0.5f));
        this.DrawRuneCircle(batch, center, quality);

        if (!target.IsEmpty && art is not null && art.TryGetItem(target.ItemId, out CompiledItemVectorArt? itemArt))
        {
            VectorRigRenderer.DrawItemIcon(batch, itemArt, center, 52f);
        }

        RectangleF iconBox = new(center.X - 34f, center.Y - 34f, 68f, 68f);
        EnchantGlint.DrawSlot(batch, in iconBox, target.Enchantments.Count, 1.4f, _time, quality);

        // The line that just changed flashes violet (green-gold for an enchant, red for a refusal).
        if (_resultTimer > 0f && _result.SlotIndex >= 0)
        {
            float k = _resultTimer / ResultSeconds;
            if (_result.Succeeded && _result.Action != EnchantAction.Cleanse && _result.LineIndex < ItemEnchantments.MaxLines)
            {
                RectangleF row = LineRect(ox, oy, _result.LineIndex);
                batch.DrawRectangle(new RectangleF(row.X - 2f, row.Y - 2f, row.Width + 4f, row.Height + 4f), EnchantGlint.Violet.WithAlphaFactor(k), 2f);
            }

            this.DrawResultBurst(batch, center, k);
        }

        if (art is null)
        {
            return;
        }

        EnchantmentCatalog catalog = inventory.Items.Rules.Enchantments;
        for (int i = 0; i < ChoiceCount; i++)
        {
            uint scroll = ChoiceScroll(catalog, i);
            RectangleF btn = ChoiceRect(ox, oy, i);
            if (scroll != 0U && art.TryGetItem(scroll, out CompiledItemVectorArt? scrollArt))
            {
                VectorRigRenderer.DrawItemIcon(batch, scrollArt, new Vector2(btn.X + 15f, btn.Y + 14f), 20f);
            }
        }
    }

    /// <summary>Draws the card's text (text pass).</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, IWorldEconomyView economy, in ItemSlot target, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(economy);
        ColorRgba black = UiPalette.TextOutline;
        ColorRgba violet = new(196, 181, 253, 255);
        spriteBatch.DrawOutlinedString(font, GameText.Get("enchanting.title"), new Vector2(ox + 310f, oy + 52f), violet, black, 1, 1f);
        ItemRules rules = inventory.Items.Rules;
        EnchantmentCatalog catalog = rules.Enchantments;
        if (_resultTimer > 0f)
        {
            string caption = _result.Succeeded
                ? (catalog.TryGet(_result.EnchantId, out EnchantDefinition shown) && _result.Action != EnchantAction.Cleanse
                    ? EnchantLineText.Name(shown, _result.Rank) + "!"
                    : GameText.Get("enchanting.label.cleansed"))
                : GameText.Get(EnchantText.ErrorKey(_result.Error));
            spriteBatch.DrawOutlinedString(
                font,
                NineSliceUiSkin.TruncateToWidth(font, caption, 220f, 1f),
                new Vector2(ox + 440f, oy + 52f),
                _result.Succeeded ? new ColorRgba(250, 214, 92, 255) : UiPalette.DangerBorder,
                black,
                1,
                1f);
        }

        if (target.IsEmpty || !rules.Items.TryGet(target.ItemId, out ItemArchetype? item))
        {
            spriteBatch.DrawOutlinedString(font, GameText.Get("forge.no_gear"), new Vector2(ox + 440f, oy + 106f), UiPalette.TextMuted, black, 1, 1f);
            return;
        }

        int tier = rules.GetItemTier(target.ItemId);
        ItemEnchantments lines = target.Enchantments;
        int count = lines.Count;
        int cap = catalog.GetMaxLines(tier);
        spriteBatch.DrawOutlinedString(font, NineSliceUiSkin.TruncateToWidth(font, inventory.Items.GetDisplayName(target.ItemId), 210f, 1.25f), new Vector2(ox + 440f, oy + 82f), UiPalette.TextPrimary, black, 1, 1.25f);
        spriteBatch.DrawOutlinedString(
            font,
            string.Concat(GameText.Format("enchanting.tier", new TextArg("tier", tier)), "   ", GameText.Format("enchanting.lines", new TextArg("count", count), new TextArg("max", cap))),
            new Vector2(ox + 440f, oy + 108f),
            count >= cap ? UiPalette.TextWarm : UiPalette.TextMuted,
            black,
            1,
            1f);

        long enchantGold = catalog.GetEnchantGold(tier, lines.AppliedCount);
        long serviceGold = catalog.GetServiceGold(tier);
        spriteBatch.DrawOutlinedString(font, GameText.Format("enchanting.next_cost", new TextArg("gold", enchantGold)), new Vector2(ox + 440f, oy + 130f), economy.LocalPlayerGold >= enchantGold ? UiPalette.TextWarm : UiPalette.DangerBorder, black, 1, 1f);
        spriteBatch.DrawOutlinedString(font, GameText.Format("enchanting.service_cost", new TextArg("gold", serviceGold)), new Vector2(ox + 440f, oy + 152f), UiPalette.TextMuted, black, 1, 1f);

        for (int i = 0; i < ItemEnchantments.MaxLines; i++)
        {
            RectangleF row = LineRect(ox, oy, i);
            if (i < count && catalog.TryGet(lines[i].EnchantId, out EnchantDefinition def))
            {
                spriteBatch.DrawOutlinedString(font, EnchantLineText.Name(def, lines[i].Rank), new Vector2(row.X + 8f, row.Y + 4f), RankColor(lines[i].Rank), black, 1, 1f);
                string effect = EnchantLineText.Effect(rules, target.ItemId, def, lines[i].Rank);
                spriteBatch.DrawOutlinedString(font, NineSliceUiSkin.TruncateToWidth(font, effect, 178f, 1f), new Vector2(row.X + 150f, row.Y + 4f), UiPalette.TextPrimary, black, 1, 1f);
            }
            else if (i < cap)
            {
                spriteBatch.DrawOutlinedString(font, i == 0 ? GameText.Get("enchanting.no_lines") : "-", new Vector2(row.X + 8f, row.Y + 4f), UiPalette.TextMuted, black, 1, 1f);
            }
        }

        float offense = catalog.GetUsedBudget(in lines, EnchantCategory.Offense);
        float defense = catalog.GetUsedBudget(in lines, EnchantCategory.Defense);
        float utility = catalog.GetUsedBudget(in lines, EnchantCategory.Utility);
        spriteBatch.DrawOutlinedString(
            font,
            NineSliceUiSkin.TruncateToWidth(
                font,
                GameText.Format(
                    "enchanting.budget",
                    new TextArg("offense", (int)MathF.Round(offense)),
                    new TextArg("offense_max", (int)catalog.OffenseBudget),
                    new TextArg("defense", (int)MathF.Round(defense)),
                    new TextArg("defense_max", (int)catalog.DefenseBudget),
                    new TextArg("utility", (int)MathF.Round(utility)),
                    new TextArg("utility_max", (int)catalog.UtilityBudget)),
                336f,
                1f),
            new Vector2(ox + 310f, oy + LineRowY + (4f * LineRowH) + 6f),
            UiPalette.TextMuted,
            black,
            1,
            1f);

        int pool = CountPool(catalog, item, tier, in lines);
        string poolText = count >= cap
            ? GameText.Get("enchanting.cap_reached")
            : pool > 0 ? GameText.Format("enchanting.pool", new TextArg("count", pool)) : GameText.Get("enchanting.pool_empty");
        spriteBatch.DrawOutlinedString(font, poolText, new Vector2(ox + 310f, oy + LineRowY + (4f * LineRowH) + 26f), pool > 0 && count < cap ? violet : UiPalette.TextWarm, black, 1, 1f);

        for (int i = 0; i < ChoiceCount; i++)
        {
            RectangleF btn = ChoiceRect(ox, oy, i);
            uint scroll = ChoiceScroll(catalog, i);
            int have = CountItem(inventory, scroll);
            bool reaches = i > 2 || catalog.ScrollReachesTier(scroll, tier);
            spriteBatch.DrawOutlinedString(font, GameText.Format("enchanting.scroll.count", new TextArg("count", have)), new Vector2(btn.X + 30f, btn.Y + 6f), have > 0 ? UiPalette.TextPrimary : UiPalette.TextMuted, black, 1, 1f);
            NineSliceUiSkin.DrawCenteredText(
                spriteBatch,
                font,
                NineSliceUiSkin.TruncateToWidth(font, GameText.Get(s_choiceKeys[i]), btn.Width - 6f, 1f),
                new RectangleF(btn.X, btn.Y + 20f, btn.Width, 18f),
                reaches ? UiPalette.TextMuted : UiPalette.DangerBorder,
                black,
                1f);
        }

        string label = this.IsPending
            ? GameText.Get("enchanting.working")
            : this.Action switch
            {
                EnchantAction.Cleanse => GameText.Get(_selectedLine >= 0 ? "enchanting.button.cleanse" : "enchanting.pick_line"),
                EnchantAction.Reroll => GameText.Get(_selectedLine >= 0 ? "enchanting.button.reroll" : "enchanting.pick_line"),
                EnchantAction.Enchant when count >= cap => GameText.Get("enchanting.cap_reached"),
                EnchantAction.Enchant => !catalog.ScrollReachesTier(this.ResolveScroll(rules), tier)
                    ? GameText.Format("enchanting.scroll.too_weak", new TextArg("tier", tier))
                    : string.Concat(GameText.Get("enchanting.button.enchant"), "  (", enchantGold.ToString(System.Globalization.CultureInfo.InvariantCulture), "g)"),
                _ => string.Empty,
            };
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, label, ForgeAnvilLayout.GetForgeButtonRect(ox, oy), UiPalette.TextPrimary, black, 1f);
    }

    /// <summary>Gets line row <paramref name="index"/>.</summary>
    internal static RectangleF LineRect(float ox, float oy, int index) => new(ox + 310f, oy + LineRowY + (index * LineRowH), 336f, LineRowH - 2f);

    /// <summary>Gets scroll choice button <paramref name="index"/>.</summary>
    internal static RectangleF ChoiceRect(float ox, float oy, int index)
    {
        float w = (336f - ((ChoiceCount - 1) * 6f)) / ChoiceCount;
        return new RectangleF(ox + 310f + (index * (w + 6f)), oy + ChoiceY, w, ChoiceH);
    }

    private static int CountItem(IWorldInventoryView inventory, uint itemId)
    {
        if (itemId == 0U)
        {
            return 0;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        int total = 0;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit && i < slots.Length; i++)
        {
            if (slots[i].ItemId == itemId)
            {
                total += slots[i].Quantity;
            }
        }

        return total;
    }

    private static uint ChoiceScroll(EnchantmentCatalog catalog, int choice) => choice switch
    {
        0 => catalog.GetScrollItemId(ScrollGrade.Minor),
        1 => catalog.GetScrollItemId(ScrollGrade.Greater),
        2 => catalog.GetScrollItemId(ScrollGrade.Ancient),
        3 => catalog.CleansingScrollId,
        4 => catalog.RerollScrollId,
        _ => 0U,
    };

    private static int CountPool(EnchantmentCatalog catalog, ItemArchetype item, int tier, in ItemEnchantments lines)
    {
        int count = 0;
        foreach (EnchantDefinition def in catalog.All)
        {
            if (def.Weight > 0 && EnchantmentCatalog.FitsItem(def, item, tier) && catalog.CanAdd(def, in lines))
            {
                count++;
            }
        }

        return count;
    }

    private static ColorRgba RankColor(byte rank) => rank switch
    {
        5 => new ColorRgba(250, 204, 21, 255),
        4 => new ColorRgba(244, 114, 182, 255),
        3 => new ColorRgba(196, 181, 253, 255),
        2 => new ColorRgba(147, 197, 253, 255),
        _ => new ColorRgba(203, 213, 225, 255),
    };

    // Eight rune blocks orbit the item: slowly at rest, fast while the server weaves.
    private void DrawRuneCircle(GeometryBatch batch, Vector2 center, GraphicsQuality quality)
    {
        float speed = this.IsPending ? 4.2f : 0.6f;
        float radius = this.IsPending ? 40f + (2f * MathF.Sin(_time * 9f)) : 42f;
        int runes = quality == GraphicsQuality.Low ? 4 : 8;
        float px = 3f;
        for (int i = 0; i < runes; i++)
        {
            float a = (_time * speed) + (i * MathF.Tau / runes);
            float x = MathF.Floor(center.X + (MathF.Cos(a) * radius) - (px * 0.5f));
            float y = MathF.Floor(center.Y + (MathF.Sin(a) * radius * 0.9f) - (px * 0.5f));
            ColorRgba c = (i % 2) == 0 ? EnchantGlint.Violet : EnchantGlint.Deep;
            batch.FillRectangle(new RectangleF(x, y, px, px), c.WithAlphaFactor(this.IsPending ? 1f : 0.65f));
            if (quality == GraphicsQuality.High && (i % 2) == 0)
            {
                batch.FillRectangle(new RectangleF(x + px, y, 1f, px), EnchantGlint.Core.WithAlphaFactor(0.5f));
            }
        }
    }

    // A result bursts pixel stars outwards from the item (red sparks for a refusal).
    private void DrawResultBurst(GeometryBatch batch, Vector2 center, float k)
    {
        float t = 1f - k;
        float radius = 14f + (t * 46f);
        for (int i = 0; i < 10; i++)
        {
            float a = (i * MathF.Tau / 10f) + 0.3f;
            Vector2 at = center + new Vector2(MathF.Cos(a) * radius, MathF.Sin(a) * radius * 0.85f);
            if (_result.Succeeded)
            {
                EnchantGlint.DrawStar(batch, at, 2f, k > 0.5f ? 2 : 1, k);
            }
            else
            {
                batch.FillRectangle(new RectangleF(MathF.Floor(at.X), MathF.Floor(at.Y), 2f, 2f), UiPalette.DangerBorder.WithAlphaFactor(k));
            }
        }
    }
}
