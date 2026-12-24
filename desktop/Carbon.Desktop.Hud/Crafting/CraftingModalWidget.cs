// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Ui.Fonts;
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
using Carbon.Survival.Food;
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
    private int _quantity = 1;

    private readonly RecipeSearch _search = new();
    private readonly CraftingStationProbe _station = new();
    private readonly InventoryContainer _scratch = new(PlayerInventoryLayout.TotalCapacity);
    private readonly ItemSlot[] _planSlots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private (CraftingRecipe? Recipe, long Gold, long Fee, bool InReach, int Storage) _planKey;
    private CraftPlan _plan;
    private long _fee;
    private bool _feeKnown;
    private bool _inReach;
    private readonly CachedLabel<int> _quantityLabel = new();
    private (uint Item, ItemRules? Rules, FoodCatalog? Foods, int Language) _summaryKey;
    private string _summary = string.Empty;
    private readonly ItemCard _card = new();
    private bool _tooltipShown;
    private RectangleF _tooltipRect;

    /// <summary>Gets or sets the search box; its focus is what makes the keyboard type into it.</summary>
    public SocialTextInput SearchInput { get; set; } = new(maxLength: 32);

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

    /// <summary>Gets the fee the chosen quantity takes.</summary>
    internal long BatchFee => _fee * _quantity;

    /// <summary>Gets the units of <paramref name="ingredient"/> the chosen quantity takes.</summary>
    internal int BatchNeed(in RecipeIngredient ingredient) => ingredient.Quantity * _quantity;

    public void Scroll(int delta) => _scrollOffset = Math.Max(0, _scrollOffset + delta);

    public bool TryHandleClick(
        Vector2 mousePos,
        IWorldReadModel world,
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
        this.SearchInput.IsFocused = GetSearchRect(in layout).Contains(mousePos);
        if (this.SearchInput.IsFocused)
        {
            return true;
        }

        this.ApplySearch(world.Items, world, slots);
        for (int t = 0; t < s_tabLabels.Length; t++)
        {
            if (GetFilterTabRect(in layout, t).Contains(mousePos))
            {
                _activeTab = t;
                _scrollOffset = 0;
                this.SelectFirstMatching(world.Items, world, slots);
                return true;
            }
        }

        if (GetCraftableFilterRect(in layout).Contains(mousePos))
        {
            _craftableOnly = !_craftableOnly;
            _scrollOffset = 0;
            this.SelectFirstMatching(world.Items, world, slots);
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

        if (world.Items.Rules.Recipes.TryGet(_selectedRecipeId, out CraftingRecipe? selected))
        {
            this.Plan(world, slots, selected);
            if (GetMinusRect(in layout).Contains(mousePos))
            {
                _quantity = Math.Max(1, _quantity - 1);
                return true;
            }

            if (GetPlusRect(in layout).Contains(mousePos))
            {
                _quantity = Math.Clamp(_quantity + 1, 1, Math.Max(1, _plan.Max));
                return true;
            }

            if (GetMaxRect(in layout).Contains(mousePos))
            {
                _quantity = Math.Max(1, _plan.Max);
                return true;
            }

            if (GetCraftButtonRect(in layout).Contains(mousePos))
            {
                if (_plan.Block == CraftBlock.None)
                {
                    craftRecipeId = _selectedRecipeId;
                    craftQuantity = (ushort)_quantity;
                }

                return true;
            }
        }

        ReadOnlySpan<CraftingRecipe> recipes = world.Items.Rules.Recipes.All;
        int matchIdx = 0;
        int shown = 0;
        for (int i = 0; i < recipes.Length && shown < MaxVisibleCards; i++)
        {
            CraftingRecipe rec = recipes[i];
            if (!this.MatchesFilter(world.Items, world, slots, i))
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
                _quantity = rec.Id == _selectedRecipeId ? _quantity : 1;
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
        IWorldReadModel world,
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

        this.ApplySearch(world.Items, world, slots);

        RectangleF leftPane = GetLeftPaneRect(in layout);
        RectangleF rightPane = GetRightPaneRect(in layout);
        UiSurface.DrawCard(spriteBatch, skin, in leftPane);
        UiSurface.DrawCard(spriteBatch, skin, in rightPane);
        RectangleF search = GetSearchRect(in layout);
        this.SearchInput.DrawSkin(spriteBatch, skin, in search, mouseScreenPos.HasValue && search.Contains(mouseScreenPos.Value));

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
        int totalMatches = this.CountMatches(world.Items, world, slots, recipes);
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
            if (!this.MatchesFilter(world.Items, world, slots, i))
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

            this.Plan(world, slots, selectedRec);
            UiSurface.DrawSlot(spriteBatch, skin, GetQuantityRect(in layout), empty: false, hover: false);
            DrawAction(spriteBatch, skin, GetMinusRect(in layout), UiButtonKind.Secondary, _quantity > 1, mouseScreenPos, pointerDown);
            DrawAction(spriteBatch, skin, GetPlusRect(in layout), UiButtonKind.Secondary, _quantity < _plan.Max, mouseScreenPos, pointerDown);
            DrawAction(spriteBatch, skin, GetMaxRect(in layout), UiButtonKind.Secondary, _quantity < _plan.Max, mouseScreenPos, pointerDown);
            DrawAction(spriteBatch, skin, GetCraftButtonRect(in layout), UiButtonKind.Primary, _plan.Block == CraftBlock.None, mouseScreenPos, pointerDown);
        }
    }

    private static void DrawAction(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF button, UiButtonKind kind, bool enabled, Vector2? mouse, bool pointerDown) =>
        UiButton.Draw(spriteBatch, skin, in button, kind, UiButton.Resolve(in button, mouse, pointerDown, enabled));

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldInventoryView world,
        IVectorArtLibrary? art,
        BitmapFont font,
        int viewportWidth,
        int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        ReadOnlySpan<CraftingRecipe> recipes = world.Items.Rules.Recipes.All;
        int totalMatches = this.CountMatches(world.Items, world, slots, recipes);
        int maxScroll = Math.Max(0, totalMatches - MaxVisibleCards);
        int clampedOffset = Math.Min(_scrollOffset, maxScroll);

        UiWindowFrame.DrawCloseGlyph(batch, WindowRect(in layout), s);
        RectangleF search = GetSearchRect(in layout);
        this.SearchInput.DrawCaret(batch, font, in search);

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
            if (!this.MatchesFilter(world.Items, world, slots, i))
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
                Vector2 iconCenter = new(rowRect.X + MathF.Round(26f * s), rowRect.Y + MathF.Round(24f * s));
                VectorRigRenderer.DrawItemIcon(batch, rowArt, iconCenter, MathF.Round(28f * s));
            }

            Vector2 mark = new(rowRect.Right - MathF.Round(10f * s), rowRect.Y + (rowRect.Height * 0.5f));
            if (CraftStock.CanCraft(world, slots, rec))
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

                if (PlayerInventoryLayout.CountItem(slots, selectedRec.Ingredients[k].ItemId) + world.CountInStorage(selectedRec.Ingredients[k].ItemId) < this.BatchNeed(selectedRec.Ingredients[k]))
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
        IWorldReadModel world,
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
        int totalMatches = this.CountMatches(world.Items, world, slots, recipes);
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

        RectangleF search = GetSearchRect(in layout);
        this.SearchInput.DrawText(spriteBatch, font, in search, GameText.Get("craft.search"));

        RectangleF up = GetScrollUpRect(in layout);
        RectangleF down = GetScrollDownRect(in layout);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "^", UiButton.LabelRect(in up, UiButton.Resolve(in up, mouseScreenPos, pointerDown)), UiPalette.TextPrimary, black, UiMetrics.BodyScale);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "v", UiButton.LabelRect(in down, UiButton.Resolve(in down, mouseScreenPos, pointerDown)), UiPalette.TextPrimary, black, UiMetrics.BodyScale);

        int matchIdx = 0;
        int shown = 0;
        for (int i = 0; i < recipes.Length && shown < MaxVisibleCards; i++)
        {
            CraftingRecipe rec = recipes[i];
            if (!this.MatchesFilter(world.Items, world, slots, i))
            {
                continue;
            }

            if (matchIdx < clampedOffset)
            {
                matchIdx++;
                continue;
            }

            RectangleF rowRect = GetRecipeRowRect(in layout, shown);
            bool canCraft = CraftStock.CanCraft(world, slots, rec);
            float textX = rowRect.X + MathF.Round(52f * s);
            float textMaxW = rowRect.Width - MathF.Round(70f * s);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _text.RowName(shown, world.Items.GetDisplayName(rec.Output.ItemId), rec.Output.Quantity), new Vector2(textX, rowRect.Y + MathF.Round(5f * s)), textMaxW, canCraft ? UiPalette.TextPrimary : UiPalette.TextMuted, black, UiMetrics.BodyScale);

            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _text.ShortTag(shown, world.Items.Rules, rec.Output.ItemId), new Vector2(textX, rowRect.Y + MathF.Round(26f * s)), textMaxW, UiPalette.TextMuted, black, UiMetrics.BodyScale);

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

            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _text.Owned(owned), new Vector2(headerX, showcase.Y + MathF.Round(32f * s)), headerMaxW, UiPalette.TextMuted, black, UiMetrics.BodyScale);

            ColorRgba stationColor = selectedRec.Station == CraftingStation.None ? UiPalette.TextMuted : _inReach ? UiPalette.SuccessText : UiPalette.DangerText;
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _text.Station(selectedRec.Station, _inReach), new Vector2(headerX, showcase.Y + MathF.Round(52f * s)), headerMaxW, stationColor, black, UiMetrics.BodyScale);

            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, this.Summary(world, outId), new Vector2(statBar.X + MathF.Round(10f * s), statBar.Y + MathF.Round(5f * s)), statBar.Width - MathF.Round(16f * s), UiPalette.TextPrimary, black, UiMetrics.BodyScale);

            float detailPad = MathF.Round(12f * s);
            float headingY = statBar.Bottom + MathF.Round(8f * s);
            float headingW = rightPane.Width - (detailPad * 2f);
            if (_feeKnown && _fee > 0)
            {
                string fee = _text.Fee(this.BatchFee);
                float feeW = font.MeasureString(fee, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
                spriteBatch.DrawOutlinedString(font, fee, new Vector2(rightPane.Right - detailPad - feeW, headingY), world.LocalPlayerGold >= this.BatchFee ? UiPalette.TextWarm : UiPalette.DangerText, black, 1, UiMetrics.BodyScale);
                headingW -= feeW + detailPad;
            }

            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, GameText.Get("craft.ingredients"), new Vector2(rightPane.X + detailPad, headingY), headingW, UiPalette.TextWarm, black, UiMetrics.BodyScale);

            for (int k = 0; k < selectedRec.Ingredients.Count; k++)
            {
                RecipeIngredient ing = selectedRec.Ingredients[k];
                int have = PlayerInventoryLayout.CountItem(slots, ing.ItemId);
                int need = this.BatchNeed(in ing);
                int stored = world.CountInStorage(ing.ItemId);
                bool ok = have + stored >= need;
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
                string countStr = _text.IngredientCount(k, have, stored, need);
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

            RectangleF reason = GetReasonRect(in layout);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _text.Reason(_plan.Block, selectedRec.Station), new Vector2(reason.X, reason.Y), reason.Width, UiPalette.DangerText, black, UiMetrics.BodyScale);

            DrawActionLabel(spriteBatch, font, "-", GetMinusRect(in layout), _quantity > 1, mouseScreenPos, pointerDown);
            RectangleF quantity = GetQuantityRect(in layout);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, _quantityLabel.Get(_quantity, static q => $"{q}"), quantity, UiPalette.TextPrimary, black, UiMetrics.BodyScale);
            DrawActionLabel(spriteBatch, font, "+", GetPlusRect(in layout), _quantity < _plan.Max, mouseScreenPos, pointerDown);
            DrawActionLabel(spriteBatch, font, GameText.Get("craft.max"), GetMaxRect(in layout), _quantity < _plan.Max, mouseScreenPos, pointerDown);
            DrawActionLabel(spriteBatch, font, GameText.Get("craft.craft_button"), GetCraftButtonRect(in layout), _plan.Block == CraftBlock.None, mouseScreenPos, pointerDown);
        }
    }

    private static void DrawActionLabel(SpriteBatch spriteBatch, BitmapFont font, string label, in RectangleF button, bool enabled, Vector2? mouse, bool pointerDown) =>
        UiButton.DrawLabel(spriteBatch, font, label, in button, UiButton.Resolve(in button, mouse, pointerDown, enabled));

    /// <summary>
    /// Draws the panel of the item tooltip of the hovered recipe row, or of the selected recipe's icon, on top of the
    /// window. <see cref="DrawTooltipText"/> writes its lines.
    /// </summary>
    public void DrawTooltipPanel(GeometryBatch batch, GameFontSet fonts, IWorldReadModel world, int viewportWidth, int viewportHeight, Vector2? mouseScreenPos)
    {
        _tooltipShown = false;
        if (mouseScreenPos is not { } mouse)
        {
            return;
        }

        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        if (!this.TryGetHovered(world.Items, world, slots, in layout, mouse, out CraftingRecipe? recipe, out RectangleF anchor))
        {
            return;
        }

        ItemRules rules = world.Items.Rules;
        uint itemId = recipe.Output.ItemId;
        float durability = rules.Items.TryGet(itemId, out ItemArchetype? def) ? def.MaxDurability : 0f;
        ItemSlot output = new(itemId, recipe.Output.Quantity, Durability: durability);

        _ = _card.Fill(world, in output);
        _tooltipRect = TooltipRenderer.Place(_card.Lines, fonts, in anchor, WindowRect(in layout), viewportWidth, viewportHeight, layout.Scale, layout.TextScale);
        _tooltipShown = true;
        ItemCard.DrawPanel(batch, world, itemId, in _tooltipRect, layout.Scale);
    }

    /// <summary>Writes the lines of the tooltip <see cref="DrawTooltipPanel"/> drew this frame.</summary>
    public void DrawTooltipText(SpriteBatch spriteBatch, GameFontSet fonts, int viewportWidth, int viewportHeight)
    {
        if (!_tooltipShown)
        {
            return;
        }

        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        TooltipRenderer.DrawLines(spriteBatch, fonts, _card.Lines, in _tooltipRect, layout.Scale, layout.TextScale);
    }

    private bool TryGetHovered(
        SyncedItemCatalog items,
        IWorldInventoryView storage,
        ReadOnlySpan<ItemSlot> slots,
        in PlayerModalLayout layout,
        Vector2 mouse,
        [NotNullWhen(true)] out CraftingRecipe? recipe,
        out RectangleF anchor)
    {
        anchor = GetOutputIconRect(in layout);
        if (anchor.Contains(mouse))
        {
            return items.Rules.Recipes.TryGet(_selectedRecipeId, out recipe);
        }

        ReadOnlySpan<CraftingRecipe> recipes = items.Rules.Recipes.All;
        int matchIdx = 0;
        int shown = 0;
        for (int i = 0; i < recipes.Length && shown < MaxVisibleCards; i++)
        {
            if (!this.MatchesFilter(items, storage, slots, i) || matchIdx++ < _scrollOffset)
            {
                continue;
            }

            anchor = GetRecipeRowRect(in layout, shown++);
            if (anchor.Contains(mouse))
            {
                recipe = recipes[i];
                return true;
            }
        }

        recipe = null;
        return false;
    }

    private string Summary(IWorldReadModel world, uint itemId)
    {
        (uint, ItemRules?, FoodCatalog?, int) key = (itemId, world.Items.Rules, world.Foods.Current, GameText.Current.Version);
        if (key != _summaryKey)
        {
            _summaryKey = key;
            _summary = ItemTooltipBuilder.Summary(world.Items, itemId, world.Foods);
        }

        return _summary;
    }

    // Reach, fee and the possible quantity of the selected recipe. The quantity plan reruns only when its inputs change.
    private void Plan(IWorldReadModel world, ReadOnlySpan<ItemSlot> slots, CraftingRecipe recipe)
    {
        _inReach = _station.IsInReach(world, recipe.Station);
        _feeKnown = world.Items.TryGetCraftingFee(recipe, out _fee);
        (CraftingRecipe, long, long, bool, int) key = (recipe, world.LocalPlayerGold, _fee, _inReach, world.StorageRevision);
        if (key != _planKey || !slots.SequenceEqual(_planSlots))
        {
            _planKey = key;
            slots.CopyTo(_planSlots);
            _plan = CraftPlan.Compute(_scratch, slots, recipe, world.Items.Rules.ItemCatalog, world.LocalPlayerGold, _fee, _inReach, world);
        }

        _quantity = Math.Clamp(_quantity, 1, Math.Max(1, _plan.Max));
    }

    private void ApplySearch(SyncedItemCatalog items, IWorldInventoryView storage, ReadOnlySpan<ItemSlot> slots)
    {
        if (_search.SetQuery(this.SearchInput.Text))
        {
            _scrollOffset = 0;
            this.SelectFirstMatching(items, storage, slots);
        }
    }

    private void SelectFirstMatching(SyncedItemCatalog items, IWorldInventoryView storage, ReadOnlySpan<ItemSlot> slots)
    {
        ReadOnlySpan<CraftingRecipe> recipes = items.Rules.Recipes.All;
        for (int i = 0; i < recipes.Length; i++)
        {
            if (recipes[i].Id == _selectedRecipeId && this.MatchesFilter(items, storage, slots, i))
            {
                return;
            }
        }

        for (int i = 0; i < recipes.Length; i++)
        {
            if (this.MatchesFilter(items, storage, slots, i))
            {
                _selectedRecipeId = (ushort)recipes[i].Id;
                _quantity = 1;
                return;
            }
        }
    }

    private int CountMatches(SyncedItemCatalog items, IWorldInventoryView storage, ReadOnlySpan<ItemSlot> slots, ReadOnlySpan<CraftingRecipe> recipes)
    {
        int count = 0;
        for (int i = 0; i < recipes.Length; i++)
        {
            if (this.MatchesFilter(items, storage, slots, i))
            {
                count++;
            }
        }

        return count;
    }

    private bool MatchesFilter(SyncedItemCatalog items, IWorldInventoryView storage, ReadOnlySpan<ItemSlot> slots, int index)
    {
        ItemRules rules = items.Rules;
        CraftingRecipe recipe = rules.Recipes.All[index];

        // Furnace recipes are smelted over time in a placed furnace's own window, never crafted here (ADR-053).
        if (recipe.Station == CraftingStation.Furnace)
        {
            return false;
        }

        if (_craftableOnly && !CraftStock.CanCraft(storage, slots, recipe))
        {
            return false;
        }

        if (!_search.Matches(items, index))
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
