// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Hud.Character;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.Hud.Crafting;

/// <summary>
/// Compact, two-pane Crafting Workshop window (<c>[C]</c>) framed inside the dedicated
/// <see cref="PlayerModalTabs.ComputeCraftingLayout"/> workspace (SRP).
/// </summary>
internal sealed class CraftingModalWidget
{
    private const int MaxVisibleCards = 7;

    private static readonly string[] s_tabLabels = CraftingText.TabKeys;

    private readonly CraftingText _text = new(MaxVisibleCards, maxIngredients: 6);
    private int _activeTab;
    private int _scrollOffset;
    private ushort _selectedRecipeId = 1;
    private bool _craftableOnly;

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.ContainsWindow(in layout, mousePos);
    }

    public void Scroll(int delta) => _scrollOffset = Math.Max(0, _scrollOffset + delta);

    public bool TryHandleClick(
        Vector2 mousePos,
        IWorldInventoryView world,
        int viewportWidth,
        int viewportHeight,
        out ushort craftRecipeId,
        out ushort craftQuantity)
    {
        craftRecipeId = 0;
        craftQuantity = 0;

        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        if (!this.ContainsPoint(mousePos, viewportWidth, viewportHeight))
        {
            return false;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        for (int t = 0; t < s_tabLabels.Length; t++)
        {
            if (GetFilterTabRect(in layout, t).Contains(mousePos))
            {
                _activeTab = t;
                _scrollOffset = 0;
                this.SelectFirstMatching(world.Items.Rules, slots);
                return true;
            }
        }

        if (GetCraftableFilterRect(in layout).Contains(mousePos))
        {
            _craftableOnly = !_craftableOnly;
            _scrollOffset = 0;
            this.SelectFirstMatching(world.Items.Rules, slots);
            return true;
        }

        if (GetScrollUpRect(in layout).Contains(mousePos))
        {
            this.Scroll(-1);
            return true;
        }

        if (GetScrollDownRect(in layout).Contains(mousePos))
        {
            this.Scroll(1);
            return true;
        }

        if (GetCraft1ButtonRect(in layout).Contains(mousePos))
        {
            if (world.Items.Rules.Recipes.TryGet(_selectedRecipeId, out CraftingRecipe? rec) && PlayerInventoryLayout.CanCraft(slots, rec))
            {
                craftRecipeId = _selectedRecipeId;
                craftQuantity = 1;
            }

            return true;
        }

        if (GetCraft5ButtonRect(in layout).Contains(mousePos))
        {
            if (world.Items.Rules.Recipes.TryGet(_selectedRecipeId, out CraftingRecipe? rec) && PlayerInventoryLayout.CanCraft(slots, rec, quantity: 5))
            {
                craftRecipeId = _selectedRecipeId;
                craftQuantity = 5;
            }

            return true;
        }

        ReadOnlySpan<CraftingRecipe> recipes = world.Items.Rules.Recipes.All;
        int matchIdx = 0;
        int shown = 0;
        for (int i = 0; i < recipes.Length && shown < MaxVisibleCards; i++)
        {
            CraftingRecipe rec = recipes[i];
            if (!this.MatchesFilter(world.Items.Rules, slots, rec))
            {
                continue;
            }

            if (matchIdx < _scrollOffset)
            {
                matchIdx++;
                continue;
            }

            if (GetRecipeRowRect(in layout, shown).Contains(mousePos))
            {
                _selectedRecipeId = (ushort)rec.Id;
                return true;
            }

            matchIdx++;
            shown++;
        }

        return true;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        CarbonUiSkin skin,
        IWorldInventoryView world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        PlayerModalTabs.DrawWindowChromeSkin(spriteBatch, skin, in layout);

        RectangleF leftPane = GetLeftPaneRect(in layout);
        RectangleF rightPane = GetRightPaneRect(in layout);
        skin.DrawCard(spriteBatch, in leftPane, CarbonUiPalette.BorderSubtle, bodyAlpha: 236);
        skin.DrawCard(spriteBatch, in rightPane, CarbonUiPalette.BorderSubtle, bodyAlpha: 236);

        for (int t = 0; t < s_tabLabels.Length; t++)
        {
            RectangleF tRect = GetFilterTabRect(in layout, t);
            bool active = t == _activeTab;
            bool hover = mouseScreenPos.HasValue && tRect.Contains(mouseScreenPos.Value);
            ColorRgba fill = active ? CarbonUiPalette.SlotSelectedFill : (hover ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill);
            ColorRgba border = active ? CarbonUiPalette.BorderActive : (hover ? CarbonUiPalette.BorderOuter : CarbonUiPalette.BorderSubtle);
            skin.DrawButton(spriteBatch, in tRect, fill, border);
        }

        RectangleF filterRect = GetCraftableFilterRect(in layout);
        bool filterHover = mouseScreenPos.HasValue && filterRect.Contains(mouseScreenPos.Value);
        ColorRgba filterFill = _craftableOnly
            ? (filterHover ? CarbonUiPalette.ConfirmHoverFill : CarbonUiPalette.ConfirmFill)
            : (filterHover ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill);
        ColorRgba filterBorder = _craftableOnly
            ? CarbonUiPalette.ConfirmBorder
            : (filterHover ? CarbonUiPalette.BorderOuter : CarbonUiPalette.BorderSubtle);
        skin.DrawButton(spriteBatch, in filterRect, filterFill, filterBorder);

        RectangleF scrollUp = GetScrollUpRect(in layout);
        RectangleF scrollDown = GetScrollDownRect(in layout);
        bool upHover = mouseScreenPos.HasValue && scrollUp.Contains(mouseScreenPos.Value);
        bool downHover = mouseScreenPos.HasValue && scrollDown.Contains(mouseScreenPos.Value);
        skin.DrawButton(spriteBatch, in scrollUp, upHover ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.CardFill, upHover ? CarbonUiPalette.BorderOuter : CarbonUiPalette.BorderSubtle);
        skin.DrawButton(spriteBatch, in scrollDown, downHover ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.CardFill, downHover ? CarbonUiPalette.BorderOuter : CarbonUiPalette.BorderSubtle);

        ReadOnlySpan<CraftingRecipe> recipes = world.Items.Rules.Recipes.All;
        int totalMatches = this.CountMatches(world.Items.Rules, slots, recipes);
        int maxScroll = Math.Max(0, totalMatches - MaxVisibleCards);
        if (_scrollOffset > maxScroll)
        {
            _scrollOffset = maxScroll;
        }

        int matchIdx = 0;
        int shown = 0;
        for (int i = 0; i < recipes.Length && shown < MaxVisibleCards; i++)
        {
            CraftingRecipe rec = recipes[i];
            if (!this.MatchesFilter(world.Items.Rules, slots, rec))
            {
                continue;
            }

            if (matchIdx < _scrollOffset)
            {
                matchIdx++;
                continue;
            }

            bool sel = rec.Id == _selectedRecipeId;
            bool canCraft = PlayerInventoryLayout.CanCraft(slots, rec);
            RectangleF rowRect = GetRecipeRowRect(in layout, shown);
            bool rowHover = mouseScreenPos.HasValue && rowRect.Contains(mouseScreenPos.Value);
            ColorRgba rowFill = sel ? CarbonUiPalette.SlotSelectedFill : (rowHover ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill);
            ColorRgba rowBorder = sel
                ? CarbonUiPalette.BorderActive
                : (rowHover ? CarbonUiPalette.BorderOuter : (canCraft ? CarbonUiPalette.ConfirmBorder : CarbonUiPalette.BorderSubtle));
            skin.DrawSlot(spriteBatch, in rowRect, rowFill, rowBorder);

            float iconBox = MathF.Round(38f * s);
            RectangleF iconSocket = new(rowRect.X + MathF.Round(7f * s), rowRect.Y + MathF.Round(7f * s), iconBox, iconBox);
            skin.DrawInset(spriteBatch, in iconSocket, CarbonUiPalette.WindowFill, sel ? CarbonUiPalette.BorderOuter : CarbonUiPalette.BorderSubtle);

            matchIdx++;
            shown++;
        }

        if (world.Items.Rules.Recipes.TryGet(_selectedRecipeId, out CraftingRecipe? selectedRec))
        {
            bool ready = PlayerInventoryLayout.CanCraft(slots, selectedRec);
            bool ready5 = PlayerInventoryLayout.CanCraft(slots, selectedRec, quantity: 5);

            RectangleF showcase = GetShowcaseCardRect(in layout);
            skin.DrawInset(spriteBatch, in showcase, CarbonUiPalette.SlotFill, ready ? CarbonUiPalette.ConfirmBorder : CarbonUiPalette.BorderSubtle);

            RectangleF outIconBox = GetOutputIconRect(in layout);
            skin.DrawSlot(spriteBatch, in outIconBox, CarbonUiPalette.WindowFill, ready ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderOuter);

            RectangleF statBar = GetStatStripRect(in layout);
            skin.DrawInset(spriteBatch, in statBar, CarbonUiPalette.SlotFill, CarbonUiPalette.BorderSubtle);

            for (int k = 0; k < selectedRec.Ingredients.Count; k++)
            {
                RecipeIngredient ing = selectedRec.Ingredients[k];
                bool hasEnough = PlayerInventoryLayout.CountItem(slots, ing.ItemId) >= ing.Quantity;
                RectangleF ingCard = GetIngredientRect(in layout, k, selectedRec.Ingredients.Count);
                skin.DrawInset(
                    spriteBatch,
                    in ingCard,
                    CarbonUiPalette.SlotFill,
                    hasEnough ? CarbonUiPalette.ConfirmBorder : CarbonUiPalette.DangerBorder);
            }

            RectangleF craft1Rect = GetCraft1ButtonRect(in layout);
            RectangleF craft5Rect = GetCraft5ButtonRect(in layout);
            bool hover1 = mouseScreenPos.HasValue && craft1Rect.Contains(mouseScreenPos.Value);
            bool hover5 = mouseScreenPos.HasValue && craft5Rect.Contains(mouseScreenPos.Value);

            skin.DrawButton(
                spriteBatch,
                in craft1Rect,
                ready ? (hover1 ? CarbonUiPalette.ConfirmHoverFill : CarbonUiPalette.ConfirmFill) : CarbonUiPalette.SlotFill,
                ready ? CarbonUiPalette.ConfirmBorder : CarbonUiPalette.BorderSubtle);
            skin.DrawButton(
                spriteBatch,
                in craft5Rect,
                ready5 ? (hover5 ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotSelectedFill) : CarbonUiPalette.SlotFill,
                ready5 ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);
        }
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldInventoryView world,
        IVectorArtStore? art,
        int viewportWidth,
        int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        ReadOnlySpan<CraftingRecipe> recipes = world.Items.Rules.Recipes.All;
        int totalMatches = this.CountMatches(world.Items.Rules, slots, recipes);
        int maxScroll = Math.Max(0, totalMatches - MaxVisibleCards);
        int clampedOffset = Math.Min(_scrollOffset, maxScroll);

        // Scroll track and proportional thumb inside the rail between ^ and v buttons.
        RectangleF scrollUp = GetScrollUpRect(in layout);
        RectangleF scrollDown = GetScrollDownRect(in layout);
        float trackTop = scrollUp.Bottom + MathF.Round(4f * s);
        float trackBottom = scrollDown.Y - MathF.Round(4f * s);
        float trackH = trackBottom - trackTop;
        if (trackH > 8f)
        {
            float trackX = scrollUp.X + MathF.Floor((scrollUp.Width - MathF.Round(6f * s)) * 0.5f);
            float trackW = MathF.Round(6f * s);
            batch.FillRectangle(new RectangleF(trackX, trackTop, trackW, trackH), CarbonUiPalette.SlotFill);

            float thumbFrac = totalMatches <= MaxVisibleCards ? 1f : Math.Clamp(MaxVisibleCards / (float)totalMatches, 0.16f, 1f);
            float thumbH = MathF.Max(MathF.Round(12f * s), MathF.Round(trackH * thumbFrac));
            float scrollPosFrac = maxScroll > 0 ? clampedOffset / (float)maxScroll : 0f;
            float thumbY = trackTop + ((trackH - thumbH) * scrollPosFrac);
            ColorRgba thumbCol = totalMatches > MaxVisibleCards ? CarbonUiPalette.BorderOuter : CarbonUiPalette.BorderSubtle;
            batch.FillRectangle(new RectangleF(trackX, thumbY, trackW, thumbH), thumbCol);
        }

        int matchIdx = 0;
        int shown = 0;
        for (int i = 0; i < recipes.Length && shown < MaxVisibleCards; i++)
        {
            CraftingRecipe rec = recipes[i];
            if (!this.MatchesFilter(world.Items.Rules, slots, rec))
            {
                continue;
            }

            if (matchIdx < clampedOffset)
            {
                matchIdx++;
                continue;
            }

            RectangleF rowRect = GetRecipeRowRect(in layout, shown);
            if (rec.Id == _selectedRecipeId)
            {
                batch.FillRectangle(
                    new RectangleF(rowRect.X + (2f * s), rowRect.Y + (6f * s), MathF.Max(2f, 3f * s), rowRect.Height - (12f * s)),
                    CarbonUiPalette.BorderActive);
            }

            if (art is not null && art.TryGetItem(rec.Output.ItemId, out CompiledItemVectorArt? rowArt))
            {
                Vector2 iconCenter = new(rowRect.X + MathF.Round(26f * s), rowRect.Y + MathF.Round(26f * s));
                VectorRigRenderer.DrawItemIcon(batch, rowArt, iconCenter, MathF.Round(28f * s));
            }

            bool canCraft = PlayerInventoryLayout.CanCraft(slots, rec);
            batch.FillCircle(
                new Vector2(rowRect.Right - MathF.Round(10f * s), rowRect.Y + (rowRect.Height * 0.5f)),
                3.2f * s,
                canCraft ? CarbonUiPalette.ConfirmBorder : CarbonUiPalette.BorderSubtle,
                12);

            matchIdx++;
            shown++;
        }

        if (world.Items.Rules.Recipes.TryGet(_selectedRecipeId, out CraftingRecipe? selectedRec) && art is not null)
        {
            RectangleF outBox = GetOutputIconRect(in layout);
            if (art.TryGetItem(selectedRec.Output.ItemId, out CompiledItemVectorArt? outArt))
            {
                VectorRigRenderer.DrawItemIcon(
                    batch,
                    outArt,
                    new Vector2(outBox.X + (outBox.Width * 0.5f), outBox.Y + (outBox.Height * 0.5f)),
                    MathF.Round(38f * s));
            }

            for (int k = 0; k < selectedRec.Ingredients.Count; k++)
            {
                if (art.TryGetItem(selectedRec.Ingredients[k].ItemId, out CompiledItemVectorArt? ingArt))
                {
                    RectangleF ingCard = GetIngredientRect(in layout, k, selectedRec.Ingredients.Count);
                    VectorRigRenderer.DrawItemIcon(
                        batch,
                        ingArt,
                        new Vector2(ingCard.X + MathF.Round(20f * s), ingCard.Y + (ingCard.Height * 0.5f)),
                        MathF.Min(MathF.Round(24f * s), ingCard.Height - MathF.Round(6f * s)));
                }
            }
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldInventoryView world,
        int viewportWidth,
        int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        ColorRgba black = CarbonUiPalette.TextOutline;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        ReadOnlySpan<CraftingRecipe> recipes = world.Items.Rules.Recipes.All;
        int totalMatches = this.CountMatches(world.Items.Rules, slots, recipes);
        int maxScroll = Math.Max(0, totalMatches - MaxVisibleCards);
        int clampedOffset = Math.Min(_scrollOffset, maxScroll);

        PlayerModalTabs.DrawWindowChromeText(
            spriteBatch,
            font,
            in layout,
            GameText.Get("craft.title"),
            rightBadge: _text.MatchBadge(totalMatches, recipes.Length),
            highlightBadge: _craftableOnly);

        for (int t = 0; t < s_tabLabels.Length; t++)
        {
            RectangleF tRect = GetFilterTabRect(in layout, t);
            ColorRgba tc = t == _activeTab ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextPrimary;
            float tabScale = 0.86f * layout.TextScale;
            string tabText = CarbonUiSkin.TruncateToWidth(font, GameText.Get(s_tabLabels[t]), tRect.Width - MathF.Round(6f * s), tabScale);
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, tabText, in tRect, tc, black, tabScale);
        }

        RectangleF filterRect = GetCraftableFilterRect(in layout);
        float filterScale = 0.86f * layout.TextScale;
        string filterLabel = CarbonUiSkin.TruncateToWidth(font, GameText.Get(_craftableOnly ? "craft.filter.ready" : "craft.filter.all"), filterRect.Width - MathF.Round(6f * s), filterScale);
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, filterLabel, in filterRect, _craftableOnly ? CarbonUiPalette.ConfirmBorder : CarbonUiPalette.TextPrimary, black, filterScale);

        CarbonUiSkin.DrawCenteredText(spriteBatch, font, "^", GetScrollUpRect(in layout), CarbonUiPalette.TextPrimary, black, layout.TextScale);
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, "v", GetScrollDownRect(in layout), CarbonUiPalette.TextPrimary, black, layout.TextScale);

        int matchIdx = 0;
        int shown = 0;
        for (int i = 0; i < recipes.Length && shown < MaxVisibleCards; i++)
        {
            CraftingRecipe rec = recipes[i];
            if (!this.MatchesFilter(world.Items.Rules, slots, rec))
            {
                continue;
            }

            if (matchIdx < clampedOffset)
            {
                matchIdx++;
                continue;
            }

            RectangleF rowRect = GetRecipeRowRect(in layout, shown);
            bool canCraft = PlayerInventoryLayout.CanCraft(slots, rec);
            float textX = rowRect.X + MathF.Round(52f * s);
            float textMaxW = rowRect.Width - MathF.Round(70f * s);
            string outName = CarbonUiSkin.TruncateToWidth(font, _text.RowName(shown, world.Items.GetDisplayName(rec.Output.ItemId), rec.Output.Quantity), textMaxW, layout.TextScale);
            spriteBatch.DrawOutlinedString(font, outName, new Vector2(textX, rowRect.Y + MathF.Round(7f * s)), canCraft ? CarbonUiPalette.TextPrimary : CarbonUiPalette.TextMuted, black, 1, layout.TextScale);

            string summaryTag = CarbonUiSkin.TruncateToWidth(font, _text.ShortTag(shown, world.Items.Rules, rec.Output.ItemId), textMaxW, layout.TextScale);
            spriteBatch.DrawOutlinedString(font, summaryTag, new Vector2(textX, rowRect.Y + MathF.Round(29f * s)), CarbonUiPalette.TextMuted, black, 1, layout.TextScale);

            matchIdx++;
            shown++;
        }

        if (shown == 0)
        {
            RectangleF leftPane = GetLeftPaneRect(in layout);
            CarbonUiSkin.DrawCenteredText(
                spriteBatch,
                font,
                CarbonUiSkin.TruncateToWidth(font, GameText.Get("craft.no_recipes"), leftPane.Width - MathF.Round(28f * s), layout.TextScale),
                in leftPane,
                CarbonUiPalette.TextMuted,
                black,
                layout.TextScale);
        }

        if (world.Items.Rules.Recipes.TryGet(_selectedRecipeId, out CraftingRecipe? selectedRec))
        {
            RectangleF rightPane = GetRightPaneRect(in layout);
            RectangleF showcase = GetShowcaseCardRect(in layout);
            RectangleF outBox = GetOutputIconRect(in layout);
            RectangleF statBar = GetStatStripRect(in layout);
            uint outId = selectedRec.Output.ItemId;
            int owned = PlayerInventoryLayout.CountItem(slots, outId);

            float headerX = outBox.Right + MathF.Round(10f * s);
            float headerMaxW = showcase.Right - headerX - MathF.Round(10f * s);
            string title = CarbonUiSkin.TruncateToWidth(font, _text.Title(world.Items.GetDisplayName(outId), selectedRec.Output.Quantity), headerMaxW, layout.TitleScale);
            spriteBatch.DrawOutlinedString(font, title, new Vector2(headerX, showcase.Y + MathF.Round(11f * s)), CarbonUiPalette.TextWarm, black, 1, layout.TitleScale);

            string requirement = CarbonUiSkin.TruncateToWidth(font, _text.Requirement(owned, selectedRec), headerMaxW, layout.TextScale);
            spriteBatch.DrawOutlinedString(font, requirement, new Vector2(headerX, showcase.Y + MathF.Round(42f * s)), CarbonUiPalette.TextMuted, black, 1, layout.TextScale);

            string detailStats = CarbonUiSkin.TruncateToWidth(font, _text.DetailedStats(world.Items.Rules, outId), statBar.Width - MathF.Round(16f * s), layout.TextScale);
            spriteBatch.DrawOutlinedString(font, detailStats, new Vector2(statBar.X + MathF.Round(10f * s), statBar.Y + MathF.Round(5f * s)), CarbonUiPalette.TextPrimary, black, 1, layout.TextScale);

            float detailPad = MathF.Round(12f * s);
            spriteBatch.DrawOutlinedString(font, GameText.Get("craft.ingredients"), new Vector2(rightPane.X + detailPad, statBar.Bottom + MathF.Round(8f * s)), CarbonUiPalette.TextWarm, black, 1, layout.TextScale);

            for (int k = 0; k < selectedRec.Ingredients.Count; k++)
            {
                RecipeIngredient ing = selectedRec.Ingredients[k];
                int have = PlayerInventoryLayout.CountItem(slots, ing.ItemId);
                bool ok = have >= ing.Quantity;
                RectangleF ingCard = GetIngredientRect(in layout, k, selectedRec.Ingredients.Count);
                float textY = ingCard.Y + MathF.Max(0f, (ingCard.Height * 0.5f) - MathF.Round(9f * s));
                spriteBatch.DrawOutlinedString(
                    font,
                    CarbonUiSkin.TruncateToWidth(font, world.Items.GetDisplayName(ing.ItemId), ingCard.Width - MathF.Round(96f * s), layout.TextScale),
                    new Vector2(ingCard.X + MathF.Round(38f * s), textY),
                    CarbonUiPalette.TextPrimary,
                    black,
                    1,
                    layout.TextScale);
                string countStr = _text.IngredientCount(k, have, ing.Quantity);
                TextMeasureOutcome cSize = font.MeasureString(countStr, TextLayoutOptions.Default, layout.TextScale);
                spriteBatch.DrawOutlinedString(
                    font,
                    countStr,
                    new Vector2(ingCard.Right - cSize.Width - MathF.Round(10f * s), textY),
                    ok ? CarbonUiPalette.ConfirmBorder : CarbonUiPalette.DangerBorder,
                    black,
                    1,
                    layout.TextScale);
            }

            bool ready = PlayerInventoryLayout.CanCraft(slots, selectedRec);
            bool ready5 = PlayerInventoryLayout.CanCraft(slots, selectedRec, quantity: 5);
            CarbonUiSkin.DrawCenteredText(
                spriteBatch,
                font,
                GameText.Get("craft.craft_one"),
                GetCraft1ButtonRect(in layout),
                ready ? CarbonUiPalette.TextPrimary : CarbonUiPalette.TextMuted,
                black,
                layout.TextScale);
            CarbonUiSkin.DrawCenteredText(
                spriteBatch,
                font,
                GameText.Get("craft.craft_five"),
                GetCraft5ButtonRect(in layout),
                ready5 ? CarbonUiPalette.TextPrimary : CarbonUiPalette.TextMuted,
                black,
                layout.TextScale);
        }
    }

    private void SelectFirstMatching(ItemRules rules, ReadOnlySpan<ItemSlot> slots)
    {
        ReadOnlySpan<CraftingRecipe> recipes = rules.Recipes.All;
        for (int i = 0; i < recipes.Length; i++)
        {
            if (recipes[i].Id == _selectedRecipeId && this.MatchesFilter(rules, slots, recipes[i]))
            {
                return;
            }
        }

        for (int i = 0; i < recipes.Length; i++)
        {
            if (this.MatchesFilter(rules, slots, recipes[i]))
            {
                _selectedRecipeId = (ushort)recipes[i].Id;
                return;
            }
        }
    }

    private int CountMatches(ItemRules rules, ReadOnlySpan<ItemSlot> slots, ReadOnlySpan<CraftingRecipe> recipes)
    {
        int count = 0;
        for (int i = 0; i < recipes.Length; i++)
        {
            if (this.MatchesFilter(rules, slots, recipes[i]))
            {
                count++;
            }
        }

        return count;
    }

    private bool MatchesFilter(ItemRules rules, ReadOnlySpan<ItemSlot> slots, CraftingRecipe recipe)
    {
        if (_craftableOnly && !PlayerInventoryLayout.CanCraft(slots, recipe))
        {
            return false;
        }

        if (_activeTab == 0)
        {
            return true;
        }

        if (!rules.Items.TryGet(recipe.Output.ItemId, out ItemArchetype? def))
        {
            return false;
        }

        return _activeTab switch
        {
            1 => def.Category == ItemCategory.Weapon,
            2 => def.Category == ItemCategory.Armor,
            3 => def.Category == ItemCategory.Tool,
            4 => def.Category == ItemCategory.Placeable || (def.Category == ItemCategory.Tool && (def.Capabilities & ToolCapabilities.Build) != 0),
            5 => def.Category == ItemCategory.Consumable,
            _ => true,
        };
    }

    private static RectangleF GetFilterTabRect(in PlayerModalLayout layout, int tabIndex)
    {
        float s = layout.Scale;
        float filterW = MathF.Round(90f * s);
        float gap = MathF.Round(4f * s);
        float catsTotalW = layout.ContentW - filterW - MathF.Round(8f * s);
        float tabW = MathF.Floor((catsTotalW - ((s_tabLabels.Length - 1) * gap)) / s_tabLabels.Length);
        float x = layout.ContentX + (tabIndex * (tabW + gap));
        float w = tabIndex == s_tabLabels.Length - 1 ? layout.ContentX + catsTotalW - x : tabW;
        return new RectangleF(x, layout.ContentY, w, MathF.Round(28f * s));
    }

    private static RectangleF GetCraftableFilterRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float filterW = MathF.Round(90f * s);
        return new RectangleF(layout.ContentX + layout.ContentW - filterW, layout.ContentY, filterW, MathF.Round(28f * s));
    }

    private static RectangleF GetLeftPaneRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float topOffset = MathF.Round(36f * s);
        return new RectangleF(layout.ContentX, layout.ContentY + topOffset, MathF.Round(266f * s), layout.ContentH - topOffset);
    }

    private static RectangleF GetRightPaneRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float topOffset = MathF.Round(36f * s);
        float leftW = MathF.Round(266f * s);
        float gap = MathF.Round(10f * s);
        return new RectangleF(layout.ContentX + leftW + gap, layout.ContentY + topOffset, layout.ContentW - leftW - gap, layout.ContentH - topOffset);
    }

    private static RectangleF GetShowcaseCardRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF rightPane = GetRightPaneRect(in layout);
        float pad = MathF.Round(12f * s);
        return new RectangleF(rightPane.X + pad, rightPane.Y + pad, rightPane.Width - (pad * 2f), MathF.Round(74f * s));
    }

    private static RectangleF GetOutputIconRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF showcase = GetShowcaseCardRect(in layout);
        float size = MathF.Round(56f * s);
        return new RectangleF(showcase.X + MathF.Round(9f * s), showcase.Y + MathF.Round(9f * s), size, size);
    }

    private static RectangleF GetStatStripRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF showcase = GetShowcaseCardRect(in layout);
        return new RectangleF(showcase.X, showcase.Bottom + MathF.Round(8f * s), showcase.Width, MathF.Round(28f * s));
    }

    private static RectangleF GetRecipeRowRect(in PlayerModalLayout layout, int shownIndex)
    {
        float s = layout.Scale;
        RectangleF leftPane = GetLeftPaneRect(in layout);
        float pad = MathF.Round(8f * s);
        float scrollW = MathF.Round(18f * s);
        float rowW = leftPane.Width - (pad * 2f) - scrollW - MathF.Round(6f * s);
        return new RectangleF(
            leftPane.X + pad,
            leftPane.Y + pad + (shownIndex * MathF.Round(56f * s)),
            rowW,
            MathF.Round(52f * s));
    }

    private static RectangleF GetScrollUpRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF leftPane = GetLeftPaneRect(in layout);
        float pad = MathF.Round(8f * s);
        float scrollW = MathF.Round(18f * s);
        return new RectangleF(leftPane.Right - pad - scrollW, leftPane.Y + pad, scrollW, MathF.Round(22f * s));
    }

    private static RectangleF GetScrollDownRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF leftPane = GetLeftPaneRect(in layout);
        float pad = MathF.Round(8f * s);
        float scrollW = MathF.Round(18f * s);
        float scrollH = MathF.Round(22f * s);
        return new RectangleF(leftPane.Right - pad - scrollW, leftPane.Bottom - pad - scrollH, scrollW, scrollH);
    }

    /// <summary>
    /// Lays out ingredient row <paramref name="index"/> of <paramref name="count"/> between the stats strip and the craft
    /// buttons. Rows keep their natural 38px height (44px pitch) and shrink evenly only when every row would not fit.
    /// </summary>
    internal static RectangleF GetIngredientRect(in PlayerModalLayout layout, int index, int count)
    {
        float s = layout.Scale;
        RectangleF rightPane = GetRightPaneRect(in layout);
        float pad = MathF.Round(12f * s);
        float top = rightPane.Y + MathF.Round(154f * s);
        float bottom = GetCraft1ButtonRect(in layout).Y - MathF.Round(10f * s);
        float gap = MathF.Round(6f * s);
        float naturalPitch = MathF.Round(44f * s);
        float pitch = MathF.Floor(MathF.Min(naturalPitch, (bottom - top + gap) / Math.Max(1, count)));
        return new RectangleF(
            rightPane.X + pad,
            top + (index * pitch),
            rightPane.Width - (pad * 2f),
            MathF.Max(1f, pitch - gap));
    }

    internal static RectangleF GetCraft1ButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF rightPane = GetRightPaneRect(in layout);
        float pad = MathF.Round(12f * s);
        float gap = MathF.Round(8f * s);
        float totalW = rightPane.Width - (pad * 2f);
        float btnW = MathF.Floor((totalW - gap) * 0.56f);
        float btnH = MathF.Round(38f * s);
        return new RectangleF(rightPane.X + pad, rightPane.Bottom - pad - btnH, btnW, btnH);
    }

    private static RectangleF GetCraft5ButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF rightPane = GetRightPaneRect(in layout);
        float pad = MathF.Round(12f * s);
        float gap = MathF.Round(8f * s);
        float totalW = rightPane.Width - (pad * 2f);
        float w1 = MathF.Floor((totalW - gap) * 0.56f);
        float btnW = totalW - gap - w1;
        float btnH = MathF.Round(38f * s);
        return new RectangleF(rightPane.Right - pad - btnW, rightPane.Bottom - pad - btnH, btnW, btnH);
    }
}
