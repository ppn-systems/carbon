// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Codex.Bestiary;
using Carbon.App.Hud.Codex.Compendium;
using Carbon.App.Hud.Codex.Effects;
using Carbon.App.Hud.Codex.Places;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.App.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Codex;

/// <summary>The codex window (ADR-079, ADR-108): its frame and tabs, around the page of the active tab.</summary>
internal sealed class CodexModalWidget
{
    private static readonly string[] s_tabKeys = ["codex.tab.bestiary", "codex.tab.biomes", "codex.tab.places", "codex.tab.effects", "codex.tab.compendium", "codex.tab.achievements"];

    private readonly CodexCompendiumPage _compendiumPage;
    private readonly IWorldCombatView _combat;
    private readonly CodexPlacesPage _places;
    private readonly CodexEffectsPage _effects;
    private readonly ICodexSession _codex;

    // In the order of the tabs.
    private readonly ICodexPage[] _pages;
    private readonly UiTabStrip _tabs = new();
    private readonly CachedText _summary = new();

    public CodexModalWidget(IWorldCombatView combat, IWorldInventoryView inventory, ICodexSession codex, IAchievementSession achievements,
        ExploredChunks? explored = null, ICodexEffectIcons? effectIcons = null)
    {
        _combat = combat;
        _codex = codex;
        _compendiumPage = new CodexCompendiumPage(combat, inventory, codex);
        _places = new CodexPlacesPage(explored);
        _effects = new CodexEffectsPage(combat, inventory, codex, effectIcons);
        _pages = [new CodexBestiaryPage(combat, inventory, codex), new CodexAtlasPage(combat, codex), _places, _effects, _compendiumPage, new CodexAchievementsPage(achievements)];
    }

    public CodexCompendiumPage Compendium => _compendiumPage;

    public CodexPlacesPage Places => _places;

    public CodexEffectsPage Effects => _effects;

    public void Render(in WindowFrame hud, CodexModalState state, bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(state);
        SpriteBatch spriteBatch = hud.SpriteBatch;
        GeometryBatch geometryBatch = hud.Geometry;
        NineSliceUiSkin skin = hud.Skin;
        Matrix4x4 screenProj = hud.ScreenProj;
        Vector2? mouse = hud.Mouse;

        CodexModalLayout layout = CodexModalLayout.Compute(hud.ViewportWidth, hud.ViewportHeight);
        CodexFrame frame = new(hud, state, layout, pointerDown);
        ICodexPage page = this.Page(state);
        page.Prepare(in frame);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        RectangleF window = layout.Window;
        RectangleF close = layout.CloseButton;
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, mouse, pointerDown));
        RectangleF strip = layout.TabStrip;
        _tabs.Draw(spriteBatch, skin, in strip, CodexModalLayout.Tabs, (int)state.ActiveTab, hud.AnimTime, hud.ReduceMotion);
        UiSurface.DrawCard(spriteBatch, skin, layout.LeftPane);
        UiSurface.DrawCard(spriteBatch, skin, layout.RightPane);
        page.DrawSkin(spriteBatch, skin, in frame);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        UiWindowFrame.DrawCloseGlyph(geometryBatch, in window);
        page.DrawGeometry(geometryBatch, in frame);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawHeader(spriteBatch, in frame);
        page.DrawText(spriteBatch, skin, in frame);
        spriteBatch.End();

        page.DrawOverlay(spriteBatch, geometryBatch, skin, in frame);
    }

    /// <summary>Takes a click; <see langword="false"/> when it closes the window.</summary>
    public bool HandleClick(Vector2 point, CodexModalState state, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(state);
        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        if (layout.CloseButton.Contains(point) || !layout.Window.Contains(point))
        {
            return false;
        }

        int tab = UiTabStrip.HitTest(layout.TabStrip, CodexModalLayout.Tabs, point);
        if (tab >= 0)
        {
            state.ActiveTab = (CodexModalTab)tab;
        }
        else
        {
            this.Page(state).HandleClick(point, in layout, state);
        }

        return true;
    }

    /// <summary>One notch towards the player (positive) shows later rows.</summary>
    public void HandleScroll(int notches, Vector2 point, CodexModalState state, int viewportWidth, int viewportHeight)
    {
        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        if (notches != 0 && layout.Window.Contains(point))
        {
            this.Page(state).Scroll(Math.Sign(notches), point, in layout, state);
        }
    }

    public void HandleDrag(Vector2 point, bool down, CodexModalState state, int viewportWidth, int viewportHeight)
    {
        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        this.Page(state).Drag(point, down, in layout, state);
    }

    public void CollectFocus(FocusTargets targets, CodexModalState state, int viewportWidth, int viewportHeight)
    {
        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        for (int i = 0; i < CodexModalLayout.Tabs; i++)
        {
            targets.Add(layout.TabRect((CodexModalTab)i));
        }

        this.Page(state).CollectFocus(targets, in layout, state);
        targets.Add(layout.CloseButton);
    }

    /// <summary>Scrolls a wall along with the keyboard: where the next stop stands when a row had to come into view.</summary>
    public bool TryFollowFocus(in RectangleF focused, bool backwards, CodexModalState state, int viewportWidth, int viewportHeight, out RectangleF next)
    {
        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        return this.Page(state).TryFollowFocus(in focused, backwards, in layout, state, out next);
    }

    private ICodexPage Page(CodexModalState state) => _pages[Math.Clamp((int)state.ActiveTab, 0, _pages.Length - 1)];

    private void DrawHeader(SpriteBatch spriteBatch, in CodexFrame frame)
    {
        BitmapFont font = frame.Font;
        CodexModalLayout layout = frame.Layout;
        int monsters = Math.Max(1, _combat.Monsters.Current.Count);
        int found = _combat.IsLocalPlayerCreative ? monsters : Math.Min(monsters, _codex.View.DiscoveredMonsterCount);
        int biomes = _combat.IsLocalPlayerCreative ? CodexBiomeNames.Count : BitOperations.PopCount(_codex.View.DiscoveredBiomeMask);
        string summary = _summary.Format(
            "codex.summary",
            new TextArg("monsters", found),
            new TextArg("monsters_total", monsters),
            new TextArg("biomes", biomes),
            new TextArg("biomes_total", CodexBiomeNames.Count));
        float width = font.MeasureString(summary, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
        float x = layout.CloseButton.X - width - UiMetrics.CardInset;
        CodexText.At(spriteBatch, font, summary, x, layout.Window.Y + 13f, width + 1f, UiPalette.TextMuted);
        float title = layout.Window.X + UiMetrics.WindowInset;
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("codex.title"), title, layout.Window.Y, x - title - UiMetrics.Space2);

        for (int i = 0; i < CodexModalLayout.Tabs; i++)
        {
            RectangleF strip = layout.TabStrip;
            UiTabStrip.DrawText(spriteBatch, font, GameText.Get(s_tabKeys[i]), in strip, i, CodexModalLayout.Tabs, (int)frame.State.ActiveTab == i);
        }
    }
}
