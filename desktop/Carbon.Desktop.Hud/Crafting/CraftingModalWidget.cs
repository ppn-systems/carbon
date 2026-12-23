// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// Compact, two-pane Crafting Workshop window (<c>[C]</c>) framed inside the dedicated
/// <see cref="PlayerModalTabs.ComputeCraftingLayout"/> workspace (SRP).
/// </summary>
internal sealed class CraftingModalWidget
{
    internal const int MaxVisibleCards = 7;

    /// <summary>Category tabs above the recipe list.</summary>
    internal static int FilterTabCount => CraftingText.TabKeys.Length;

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

    /// <summary>Gets whether the close cross was hit.</summary>
    public static bool TryHitTestCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        return UiWindowFrame.CloseRect(WindowRect(in layout), layout.Scale).Contains(mousePos);
    }

    private static RectangleF WindowRect(in PlayerModalLayout layout) => new(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH);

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
        NineSliceUiSkin skin,
        IWorldInventoryView world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        bool pointerDown = false)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        RectangleF window = WindowRect(in layout);
        RectangleF close = UiWindowFrame.CloseRect(in window, s);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, mouseScreenPos, pointerDown), s);

        RectangleF leftPane = GetLeftPaneRect(in layout);
        RectangleF rightPane = GetRightPaneRect(in layout);
        UiSurface.DrawCard(spriteBatch, skin, in leftPane);
        UiSurface.DrawCard(spriteBatch, skin, in rightPane);

        for (int t = 0; t < s_tabLabels.Length; t++)
        {
            RectangleF tRect = GetFilterTabRect(in layout, t);
            UiButtonKind kind = t == _activeTab ? UiButtonKind.Primary : UiButtonKind.Secondary;
            UiButton.Draw(spriteBatch, skin, in tRect, kind, UiButton.Resolve(in tRect, mouseScreenPos, pointerDown));
        }

        RectangleF filterRect = GetCraftableFilterRect(in layout);
        UiButton.Draw(spriteBatch, skin, in filterRect, _craftableOnly ? UiButtonKind.Primary : UiButtonKind.Secondary, UiButton.Resolve(in filterRect, mouseScreenPos, pointerDown));

        RectangleF scrollUp = GetScrollUpRect(in layout);
        RectangleF scrollDown = GetScrollDownRect(in layout);
        UiButton.Draw(spriteBatch, skin, in scrollUp, UiButtonKind.Secondary, UiButton.Resolve(in scrollUp, mouseScreenPos, pointerDown));
        UiButton.Draw(spriteBatch, skin, in scrollDown, UiButtonKind.Secondary, UiButton.Resolve(in scrollDown, mouseScreenPos, pointerDown));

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
            RectangleF rowRect = GetRecipeRowRect(in layout, shown);
            bool rowHover = mouseScreenPos.HasValue && rowRect.Contains(mouseScreenPos.Value);
            UiSurface.DrawSlot(spriteBatch, skin, in rowRect, empty: false, rowHover, sel ? UiPalette.Ember : default);

            matchIdx++;
            shown++;
        }

        if (world.Items.Rules.Recipes.TryGet(_selectedRecipeId, out CraftingRecipe? selectedRec))
        {
            UiSurface.DrawCard(spriteBatch, skin, GetShowcaseCardRect(in layout));
            UiSurface.DrawSlot(spriteBatch, skin, GetOutputIconRect(in layout), empty: false, hover: false);
            UiSurface.DrawCard(spriteBatch, skin, GetStatStripRect(in layout));

            for (int k = 0; k < selectedRec.Ingredients.Count; k++)
            {
                UiSurface.DrawSlot(spriteBatch, skin, GetIngredientRect(in layout, k, selectedRec.Ingredients.Count), empty: false, hover: false);
            }

            RectangleF craft1Rect = GetCraft1ButtonRect(in layout);
            RectangleF craft5Rect = GetCraft5ButtonRect(in layout);
            UiButton.Draw(spriteBatch, skin, in craft1Rect, UiButtonKind.Primary, CraftState(slots, selectedRec, 1, in craft1Rect, mouseScreenPos, pointerDown));
            UiButton.Draw(spriteBatch, skin, in craft5Rect, UiButtonKind.Secondary, CraftState(slots, selectedRec, 5, in craft5Rect, mouseScreenPos, pointerDown));
        }
    }

    private static UiButtonState CraftState(ReadOnlySpan<ItemSlot> slots, CraftingRecipe recipe, int quantity, in RectangleF button, Vector2? mouse, bool pointerDown) =>
        UiButton.Resolve(in button, mouse, pointerDown, PlayerInventoryLayout.CanCraft(slots, recipe, quantity: quantity));

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldInventoryView world,
        IVectorArtLibrary? art,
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

        UiWindowFrame.DrawCloseGlyph(batch, WindowRect(in layout), s);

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
            batch.FillRectangle(new RectangleF(trackX, trackTop, trackW, trackH), UiPalette.GaugeTrack);

            float thumbFrac = totalMatches <= MaxVisibleCards ? 1f : Math.Clamp(MaxVisibleCards / (float)totalMatches, 0.16f, 1f);
            float thumbH = MathF.Max(MathF.Round(12f * s), MathF.Round(trackH * thumbFrac));
            float scrollPosFrac = maxScroll > 0 ? clampedOffset / (float)maxScroll : 0f;
            float thumbY = trackTop + ((trackH - thumbH) * scrollPosFrac);
            ColorRgba thumbCol = totalMatches > MaxVisibleCards ? UiPalette.BorderOuter : UiPalette.BorderSubtle;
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
            if (art is not null && art.TryGetItem(rec.Output.ItemId, out CompiledItemVectorArt? rowArt))
            {
                Vector2 iconCenter = new(rowRect.X + MathF.Round(26f * s), rowRect.Y + MathF.Round(26f * s));
                VectorRigRenderer.DrawItemIcon(batch, rowArt, iconCenter, MathF.Round(28f * s));
            }

            Vector2 mark = new(rowRect.Right - MathF.Round(10f * s), rowRect.Y + (rowRect.Height * 0.5f));
            if (PlayerInventoryLayout.CanCraft(slots, rec))
            {
                batch.FillCircle(mark, 3.2f * s, UiPalette.SuccessText, 12);
            }
            else
            {
                UiGlyphs.DrawLacking(batch, new RectangleF(mark.X - 5f, mark.Y - 5f, 10f, 10f));
            }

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

                if (PlayerInventoryLayout.CountItem(slots, selectedRec.Ingredients[k].ItemId) < selectedRec.Ingredients[k].Quantity)
                {
                    RectangleF lacking = GetIngredientRect(in layout, k, selectedRec.Ingredients.Count);
                    UiGlyphs.DrawLacking(batch, new RectangleF(lacking.X + MathF.Round(24f * s), lacking.Y + (lacking.Height * 0.5f), 10f, 10f));
                }
            }
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldInventoryView world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos = null,
        bool pointerDown = false)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        ColorRgba black = UiPalette.TextOutline;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        ReadOnlySpan<CraftingRecipe> recipes = world.Items.Rules.Recipes.All;
        int totalMatches = this.CountMatches(world.Items.Rules, slots, recipes);
        int maxScroll = Math.Max(0, totalMatches - MaxVisibleCards);
        int clampedOffset = Math.Min(_scrollOffset, maxScroll);

        string badge = _text.MatchBadge(totalMatches, recipes.Length);
        float badgeW = font.MeasureString(badge, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
        RectangleF window = WindowRect(in layout);
        float badgeRight = UiWindowFrame.CloseRect(in window, s).X - UiMetrics.Space3;
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("craft.title"), layout.ContentX, layout.Oy, badgeRight - badgeW - layout.ContentX - UiMetrics.Space3, s);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, badge, new Vector2(badgeRight - badgeW, layout.Oy + MathF.Round(13f * s)), badgeW + 1f, UiPalette.TextMuted, black, UiMetrics.BodyScale);

        for (int t = 0; t < s_tabLabels.Length; t++)
        {
            RectangleF tRect = GetFilterTabRect(in layout, t);
            UiButton.DrawLabel(spriteBatch, font, GameText.Get(s_tabLabels[t]), in tRect, UiButton.Resolve(in tRect, mouseScreenPos, pointerDown));
        }

        RectangleF filterRect = GetCraftableFilterRect(in layout);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get(_craftableOnly ? "craft.filter.ready" : "craft.filter.all"), in filterRect, UiButton.Resolve(in filterRect, mouseScreenPos, pointerDown));

        RectangleF up = GetScrollUpRect(in layout);
        RectangleF down = GetScrollDownRect(in layout);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "^", UiButton.LabelRect(in up, UiButton.Resolve(in up, mouseScreenPos, pointerDown)), UiPalette.TextPrimary, black, UiMetrics.BodyScale);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "v", UiButton.LabelRect(in down, UiButton.Resolve(in down, mouseScreenPos, pointerDown)), UiPalette.TextPrimary, black, UiMetrics.BodyScale);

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
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _text.RowName(shown, world.Items.GetDisplayName(rec.Output.ItemId), rec.Output.Quantity), new Vector2(textX, rowRect.Y + MathF.Round(7f * s)), textMaxW, canCraft ? UiPalette.TextPrimary : UiPalette.TextMuted, black, UiMetrics.BodyScale);

            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _text.ShortTag(shown, world.Items.Rules, rec.Output.ItemId), new Vector2(textX, rowRect.Y + MathF.Round(29f * s)), textMaxW, UiPalette.TextMuted, black, UiMetrics.BodyScale);

            matchIdx++;
            shown++;
        }

        if (shown == 0)
        {
            RectangleF leftPane = GetLeftPaneRect(in layout);
            NineSliceUiSkin.DrawCenteredTruncatedText(
                spriteBatch,
                font,
                GameText.Get("craft.no_recipes"),
                in leftPane,
                leftPane.Width - MathF.Round(28f * s),
                UiPalette.TextMuted,
                black,
                UiMetrics.BodyScale);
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
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _text.Title(world.Items.GetDisplayName(outId), selectedRec.Output.Quantity), new Vector2(headerX, showcase.Y + MathF.Round(11f * s)), headerMaxW, UiPalette.TextWarm, black, UiMetrics.TitleScale);

            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _text.Requirement(owned, selectedRec), new Vector2(headerX, showcase.Y + MathF.Round(42f * s)), headerMaxW, UiPalette.TextMuted, black, UiMetrics.BodyScale);

            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _text.DetailedStats(world.Items.Rules, outId), new Vector2(statBar.X + MathF.Round(10f * s), statBar.Y + MathF.Round(5f * s)), statBar.Width - MathF.Round(16f * s), UiPalette.TextPrimary, black, UiMetrics.BodyScale);

            float detailPad = MathF.Round(12f * s);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, GameText.Get("craft.ingredients"), new Vector2(rightPane.X + detailPad, statBar.Bottom + MathF.Round(8f * s)), rightPane.Width - (detailPad * 2f), UiPalette.TextWarm, black, UiMetrics.BodyScale);

            for (int k = 0; k < selectedRec.Ingredients.Count; k++)
            {
                RecipeIngredient ing = selectedRec.Ingredients[k];
                int have = PlayerInventoryLayout.CountItem(slots, ing.ItemId);
                bool ok = have >= ing.Quantity;
                RectangleF ingCard = GetIngredientRect(in layout, k, selectedRec.Ingredients.Count);
                float textY = ingCard.Y + MathF.Max(0f, (ingCard.Height * 0.5f) - MathF.Round(9f * s));
                NineSliceUiSkin.DrawTruncatedOutlinedString(
                    spriteBatch,
                    font,
                    world.Items.GetDisplayName(ing.ItemId),
                    new Vector2(ingCard.X + MathF.Round(38f * s), textY),
                    ingCard.Width - MathF.Round(96f * s),
                    UiPalette.TextPrimary,
                    black,
                    UiMetrics.BodyScale);
                string countStr = _text.IngredientCount(k, have, ing.Quantity);
                TextMeasureOutcome cSize = font.MeasureString(countStr, TextLayoutOptions.Default, UiMetrics.BodyScale);
                spriteBatch.DrawOutlinedString(
                    font,
                    countStr,
                    new Vector2(ingCard.Right - cSize.Width - MathF.Round(10f * s), textY),
                    ok ? UiPalette.SuccessText : UiPalette.DangerText,
                    black,
                    1,
                    UiMetrics.BodyScale);
            }

            RectangleF one = GetCraft1ButtonRect(in layout);
            RectangleF five = GetCraft5ButtonRect(in layout);
            UiButton.DrawLabel(spriteBatch, font, GameText.Get("craft.craft_one"), in one, CraftState(slots, selectedRec, 1, in one, mouseScreenPos, pointerDown));
            UiButton.DrawLabel(spriteBatch, font, GameText.Get("craft.craft_five"), in five, CraftState(slots, selectedRec, 5, in five, mouseScreenPos, pointerDown));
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
        // Furnace recipes are smelted over time in a placed furnace's own window, never crafted here (ADR-053).
        if (recipe.Station == CraftingStation.Furnace)
        {
            return false;
        }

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
}
