// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Crafting;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The crafting window (<c>[C]</c>): the frame, the filters (<see cref="RecipeFilterBar"/>), the recipe list
/// (<see cref="RecipeRows"/>), the chosen recipe (<see cref="CraftRecipePane"/>) and the card at the pointer
/// (<see cref="CraftingPointerCard"/>), in the order the passes draw them.
/// </summary>
internal sealed class CraftingModalWidget
{
    private const string TitleKey = "craft.title";

    private readonly CraftPlanner _planner = new();
    private readonly UiGlyphQueue _signs = new();
    private readonly RecipeFilterBar _filters;
    private readonly RecipeRows _rows;
    private readonly CraftPaneView _paneView = new();
    private readonly CraftingPointerCard _card;
    private readonly CachedText _stationTitle = new();

    /// <summary>Creates the window over the search box and the marks it keeps; a test passes neither.</summary>
    public CraftingModalWidget(TextFieldBuffer? searchInput = null, CharacterMarks? marks = null)
    {
        this.Pane = new CraftRecipePane { Marks = marks ?? new CharacterMarks() };
        this.Browser = new RecipeBrowser(this.Pane, _planner, searchInput ?? new TextFieldBuffer(maxLength: 32));
        _filters = new RecipeFilterBar(this.Browser);
        _rows = new RecipeRows(this.Browser, this.Pane, _planner);
        _card = new CraftingPointerCard(_rows, this.Browser, this.Pane);
    }

    /// <summary>Gets what the list holds and which recipe shows.</summary>
    internal RecipeBrowser Browser { get; }

    /// <summary>Gets the pane of the chosen recipe.</summary>
    internal CraftRecipePane Pane { get; }

    /// <summary>Orders the recipes afresh: the window was opened.</summary>
    internal void Open()
    {
        _rows.Release();
        _paneView.Forget();
        this.Browser.Open();
    }

    // "Crafting", or "Crafting: Workbench" while a station's recipes alone are listed.
    private string Title() =>
        this.Browser.Station is { } station
            ? _stationTitle.Format("craft.title_at", new TextArg("station", GameText.Get(CraftingStationNames.Key(station))))
            : GameText.Get(TitleKey);

    public void Scroll(int delta) => _ = this.Browser.List.Range.Step(delta);

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.ContainsWindow(in layout, mousePos);
    }

    /// <summary>Gets whether the close cross was hit.</summary>
    public static bool TryHitTestCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        return UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout)).Contains(mousePos);
    }

    public bool TryHandleClick(
        Vector2 mousePos,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        out ushort craftRecipeId,
        out ushort craftQuantity,
        bool shift = false)
    {
        _rows.Release();
        craftRecipeId = 0;
        craftQuantity = 0;
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        if (!this.ContainsPoint(mousePos, viewportWidth, viewportHeight))
        {
            return false;
        }

        if (_filters.ClickSearch(mousePos, in layout))
        {
            return true;
        }

        this.Browser.Refresh(world);
        if (_filters.ClickFilter(mousePos, in layout))
        {
            this.Browser.Refresh(world);
            return true;
        }

        if (_rows.Click(mousePos, in layout, world) || !this.Browser.TryGetChosen(world.Items.Rules, out CraftingRecipe? chosen))
        {
            return true;
        }

        this.Pane.Plan(_planner, world, this.Browser.Bag, chosen);
        CraftPaneClick click = this.Pane.HandleClick(mousePos, shift, in layout, chosen);
        if (click.IngredientItemId != 0U)
        {
            this.Browser.SelectRecipeOf(world, click.IngredientItemId);
        }

        craftRecipeId = click.CraftRecipeId;
        craftQuantity = click.CraftQuantity;
        return true;
    }

    /// <summary>Follows a held scroll bar.</summary>
    public void Drag(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        _rows.Drag(mousePos, in layout);
    }

    public void CollectFocus(HudFocusTargets targets, IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(targets);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        this.Browser.Refresh(world);
        _filters.CollectFocus(targets, in layout);
        _rows.CollectFocus(targets, in layout, world);
        if (this.Browser.TryGetChosen(world.Items.Rules, out CraftingRecipe? chosen))
        {
            this.Pane.Plan(_planner, world, this.Browser.Bag, chosen);
            this.Pane.CollectFocus(targets, in layout, chosen);
        }

        targets.Add(UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout)));
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        bool pointerDown = false,
        float time = 0f,
        bool reduceMotion = false)
    {
        ArgumentNullException.ThrowIfNull(skin);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        this.Browser.Refresh(world);
        RectangleF window = PlayerModalTabs.WindowRect(in layout);
        RectangleF close = UiWindowFrame.CloseRect(in window);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, mouseScreenPos, pointerDown));

        _filters.DrawSkin(spriteBatch, skin, in layout, mouseScreenPos, time, reduceMotion, pointerDown);
        _rows.DrawSkin(spriteBatch, skin, world, in layout, mouseScreenPos, pointerDown);
        if (this.Browser.TryGetChosen(world.Items.Rules, out CraftingRecipe? chosen))
        {
            this.Pane.Plan(_planner, world, this.Browser.Bag, chosen);
            _paneView.DrawSkin(spriteBatch, skin, in layout, this.Pane, chosen, mouseScreenPos, pointerDown);
        }
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        int viewportWidth,
        int viewportHeight,
        float time = 0f,
        ThingStageStyle? style = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        ThingStageStyle under = style ?? new ThingStageStyle(GraphicsQuality.High, GraphicsQuality.High, ReduceMotion: false, ReduceFlashes: false);
        this.Browser.Refresh(world);
        UiWindowFrame.DrawCloseGlyph(batch, PlayerModalTabs.WindowRect(in layout));
        _rows.DrawIcons(batch, art, world, in layout, time, under.Sheen);
        if (this.Browser.TryGetChosen(world.Items.Rules, out CraftingRecipe? chosen))
        {
            _paneView.DrawGeometry(batch, world, art, in layout, chosen, this.Pane.Rows, this.Browser.Bag, time, in under);
        }
    }

    /// <summary>Draws the cross before a fee the player cannot pay, in the geometry pass: it stands by the price's words.</summary>
    public void DrawFeeCross(GeometryBatch batch, NineSliceUiSkin skin, BitmapFont font, IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        this.Browser.Refresh(world);
        if (this.Browser.TryGetChosen(world.Items.Rules, out CraftingRecipe? chosen))
        {
            this.Pane.Plan(_planner, world, this.Browser.Bag, chosen);
            CraftFootView.DrawCross(batch, skin, font, world, in layout, this.Pane);
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos = null,
        bool pointerDown = false,
        float headerRight = 0f)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(world);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        this.Browser.Refresh(world);
        _rows.DrawCellText(spriteBatch, skin, fonts, world, in layout);
        UiWindowFrame.DrawTitle(
            spriteBatch, fonts.Ui, this.Title(),
            layout.ContentX, layout.Oy, GetCountRect(in layout, headerRight).X - layout.ContentX - UiMetrics.Space2);
        _filters.DrawText(spriteBatch, skin, fonts.Ui, in layout, RecipeBrowser.Total(world.Items.Rules, this.Browser.Station), headerRight);
        _rows.DrawText(spriteBatch, skin, fonts, world, in layout);

        if (this.Browser.TryGetChosen(world.Items.Rules, out CraftingRecipe? chosen))
        {
            this.Pane.Plan(_planner, world, this.Browser.Bag, chosen);
            _paneView.DrawText(spriteBatch, _signs, skin, fonts, world, this.Browser.Bag, in layout, this.Pane, chosen, mouseScreenPos, pointerDown);
        }

        _signs.Draw(spriteBatch, skin);
    }

    /// <summary>Draws the card of the hovered recipe row, or of the chosen recipe's items, on top of the window.</summary>
    internal void DrawCard(in HudWindowFrame frame)
    {
        if (frame.Mouse is not { } mouse)
        {
            _card.Hide();
            return;
        }

        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(frame.ViewportWidth, frame.ViewportHeight);
        this.Browser.Refresh(frame.World);
        _card.Draw(in frame, in layout, mouse);
    }
}
