// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Codex.Bestiary;
using Carbon.Desktop.Hud.Codex.Compendium;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>The codex window (ADR-079, ADR-108): its frame and tabs, around the page of the active tab.</summary>
internal sealed class CodexModalWidget
{
    private static readonly string[] s_tabKeys = ["codex.tab.bestiary", "codex.tab.biomes", "codex.tab.compendium", "codex.tab.achievements"];

    private readonly CodexCompendiumPage _compendiumPage = new();

    // In the order of the tabs.
    private readonly ICodexPage[] _pages;
    private readonly UiTabStrip _tabs = new();
    private readonly CachedText _summary = new();

    public CodexModalWidget() => _pages = [new CodexBestiaryPage(), new CodexAtlasPage(), _compendiumPage, new CodexAchievementsPage()];

    public CodexCompendiumPage Compendium => _compendiumPage;

    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        CodexModalState state,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        float animTime,
        bool pointerDown = false,
        GraphicsQuality quality = GraphicsQuality.High,
        bool reduceMotion = false)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(state);

        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        CodexFrame frame = new(world, state, layout, art, fonts, screenProj, viewportWidth, viewportHeight, mouse, pointerDown, animTime, quality, reduceMotion);
        ICodexPage page = this.Page(state);
        page.Prepare(in frame);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        RectangleF window = layout.Window;
        RectangleF close = layout.CloseButton;
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, mouse, pointerDown));
        RectangleF strip = layout.TabStrip;
        _tabs.Draw(spriteBatch, skin, in strip, CodexModalLayout.Tabs, (int)state.ActiveTab, animTime, reduceMotion);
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
    public bool HandleClick(Vector2 point, CodexModalState state, IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(world);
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
            this.Page(state).HandleClick(point, in layout, state, world);
        }

        return true;
    }

    /// <summary>One notch towards the player (positive) shows later rows.</summary>
    public void HandleScroll(int notches, Vector2 point, CodexModalState state, IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        if (notches != 0 && layout.Window.Contains(point))
        {
            this.Page(state).Scroll(Math.Sign(notches), point, in layout, state, world);
        }
    }

    public void HandleDrag(Vector2 point, bool down, CodexModalState state, int viewportWidth, int viewportHeight)
    {
        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        this.Page(state).Drag(point, down, in layout, state);
    }

    public void CollectFocus(HudFocusTargets targets, CodexModalState state, IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        for (int i = 0; i < CodexModalLayout.Tabs; i++)
        {
            targets.Add(layout.TabRect((CodexModalTab)i));
        }

        this.Page(state).CollectFocus(targets, in layout, state, world);
        targets.Add(layout.CloseButton);
    }

    private ICodexPage Page(CodexModalState state) => _pages[Math.Clamp((int)state.ActiveTab, 0, _pages.Length - 1)];

    private void DrawHeader(SpriteBatch spriteBatch, in CodexFrame frame)
    {
        BitmapFont font = frame.Font;
        CodexModalLayout layout = frame.Layout;
        IWorldReadModel world = frame.World;
        int monsters = Math.Max(1, world.Monsters.Current.Count);
        int found = world.IsLocalPlayerCreative ? monsters : Math.Min(monsters, world.Codex.View.DiscoveredMonsterCount);
        int biomes = world.IsLocalPlayerCreative ? CodexBiomeNames.Count : BitOperations.PopCount(world.Codex.View.DiscoveredBiomeMask);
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
