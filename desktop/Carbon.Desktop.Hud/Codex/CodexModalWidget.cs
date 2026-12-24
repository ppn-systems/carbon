// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>
/// 4-tab <c>[J]</c> Codex shell coordinating <see cref="CodexBestiaryPage"/>,
/// <see cref="CodexAtlasPage"/>, <see cref="CodexCompendiumPage"/> and <see cref="CodexAchievementsPage"/> (ADR-079, ADR-108).
/// </summary>
internal sealed class CodexModalWidget
{
    private readonly CodexBestiaryPage _bestiaryPage = new();
    private readonly CodexCompendiumPage _compendiumPage = new();
    private readonly CodexAtlasPage _atlasPage = new();
    private readonly CodexAchievementsPage _achievementsPage = new();
    private readonly CachedText _summary = new();

    /// <summary>Renders the full Codex modal.</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        CodexModalState state,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        float animTime,
        bool pointerDown = false)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(state);

        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        CodexView codex = world.Codex;
        bool isCreative = world.IsLocalPlayerCreative;

        switch (state.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                _bestiaryPage.Prepare(world, state);
                break;
            case CodexModalTab.Compendium:
                _compendiumPage.Prepare(world, state);
                break;
            case CodexModalTab.Achievements:
                _achievementsPage.Prepare(world, state, animTime);
                break;
            case CodexModalTab.Biomes:
            default:
                break;
        }

        // 1. Nine-slice frame, tabs & panels
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        RectangleF window = layout.Window;
        RectangleF close = layout.CloseButton;
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, mouse, pointerDown), layout.Scale);

        for (int t = 0; t < 4; t++)
        {
            CodexModalTab tab = (CodexModalTab)t;
            RectangleF tabRect = layout.GetTabRect(tab);
            DrawToggle(spriteBatch, skin, in tabRect, state.ActiveTab == tab, mouse, pointerDown);
        }

        UiSurface.DrawCard(spriteBatch, skin, layout.LeftPane);
        UiSurface.DrawCard(spriteBatch, skin, layout.RightPane);

        switch (state.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                _bestiaryPage.DrawSkin(spriteBatch, skin, in layout, state, mouse, pointerDown);
                break;
            case CodexModalTab.Biomes:
                CodexAtlasPage.DrawSkin(spriteBatch, skin, in layout, state, mouse);
                break;
            case CodexModalTab.Compendium:
                _compendiumPage.DrawSkin(spriteBatch, skin, in layout, state, mouse, pointerDown);
                break;
            case CodexModalTab.Achievements:
                _achievementsPage.DrawSkin(spriteBatch, skin, in layout, state, mouse, pointerDown);
                break;
            default:
                break;
        }

        spriteBatch.End();

        // 2. Vector geometry
        geometryBatch.Begin(screenProj);
        UiWindowFrame.DrawCloseGlyph(geometryBatch, in window, layout.Scale);
        switch (state.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                _bestiaryPage.DrawGeometry(geometryBatch, in layout, state, codex, art, isCreative, animTime);
                break;
            case CodexModalTab.Biomes:
                CodexAtlasPage.DrawGeometry(geometryBatch, in layout, codex, art, isCreative);
                break;
            case CodexModalTab.Compendium:
                _compendiumPage.DrawGeometry(geometryBatch, in layout, state, world, codex, art, isCreative);
                break;
            case CodexModalTab.Achievements:
            default:
                break;
        }

        geometryBatch.End();

        // 3. Text layer
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawChromeText(spriteBatch, font, in layout, world, codex, isCreative, mouse, pointerDown);
        switch (state.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                _bestiaryPage.DrawText(spriteBatch, font, in layout, state, codex, isCreative, mouse, pointerDown);
                break;
            case CodexModalTab.Biomes:
                _atlasPage.DrawText(spriteBatch, skin, font, in layout, state, world, codex, isCreative, mouse, viewportWidth, viewportHeight);
                break;
            case CodexModalTab.Compendium:
                _compendiumPage.DrawText(spriteBatch, skin, font, in layout, state, world, codex, isCreative, mouse, pointerDown, viewportWidth, viewportHeight);
                break;
            case CodexModalTab.Achievements:
                _achievementsPage.DrawText(spriteBatch, font, in layout, mouse, pointerDown);
                break;
            default:
                break;
        }

        spriteBatch.End();
    }

    /// <summary>Handles left-clicks inside the Codex modal; returns whether the modal should remain open.</summary>
    public bool HandleClick(
        Vector2 mousePos,
        CodexModalState state,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(world);

        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        if (layout.CloseButton.Contains(mousePos) || !layout.Window.Contains(mousePos))
        {
            return false;
        }

        for (int t = 0; t < 4; t++)
        {
            CodexModalTab tab = (CodexModalTab)t;
            if (layout.GetTabRect(tab).Contains(mousePos))
            {
                state.ActiveTab = tab;
                return true;
            }
        }

        switch (state.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                _bestiaryPage.HandleClick(mousePos, in layout, state, world);
                break;
            case CodexModalTab.Biomes:
                CodexAtlasPage.HandleClick(mousePos, in layout, state);
                break;
            case CodexModalTab.Compendium:
                _compendiumPage.HandleClick(mousePos, in layout, state, world);
                break;
            case CodexModalTab.Achievements:
                _achievementsPage.HandleClick(mousePos, in layout, state, world);
                break;
            default:
                break;
        }

        return true;
    }

    /// <summary>Handles mouse-wheel scrolling inside the active Codex tab.</summary>
    public bool HandleScroll(int delta, Vector2 mousePos, CodexModalState state, IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        if (delta == 0)
        {
            return false;
        }

        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        if (!layout.Window.Contains(mousePos))
        {
            return false;
        }

        int step = delta > 0 ? -1 : 1;
        return state.ActiveTab switch
        {
            CodexModalTab.Bestiary => _bestiaryPage.HandleScroll(step, state, world),
            CodexModalTab.Compendium => _compendiumPage.HandleScroll(step, state, world),
            CodexModalTab.Biomes or CodexModalTab.Achievements or _ => false,
        };
    }

    /// <summary>Draws a tab or filter chip: a button, with the ember bar under the selected one.</summary>
    internal static void DrawToggle(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, bool selected, Vector2? mouse, bool pointerDown)
    {
        UiButton.Draw(spriteBatch, skin, in bounds, UiButtonKind.Secondary, UiButton.Resolve(in bounds, mouse, pointerDown));
        if (selected)
        {
            skin.DrawFill(spriteBatch, new RectangleF(bounds.X, bounds.Bottom - 3f, bounds.Width, 3f), UiPalette.Ember);
        }
    }

    private void DrawChromeText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in CodexModalLayout layout,
        IWorldReadModel world,
        CodexView codex,
        bool isCreative,
        Vector2? mouse,
        bool pointerDown)
    {
        float s = layout.Scale;
        ColorRgba outline = UiPalette.TextOutline;

        int totalMonsters = Math.Max(1, world.Monsters.Current.Count);
        int foundMonsters = isCreative ? totalMonsters : Math.Min(totalMonsters, codex.DiscoveredMonsterCount);
        int foundBiomes = isCreative ? CodexAtlasPage.TotalBiomes : BitOperations.PopCount(codex.DiscoveredBiomeMask);
        string summary = _summary.Format("codex.summary", new TextArg("monsters", foundMonsters), new TextArg("monsters_total", totalMonsters), new TextArg("biomes", foundBiomes), new TextArg("biomes_total", CodexAtlasPage.TotalBiomes));
        float sumW = font.MeasureString(summary, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
        float sumX = layout.CloseButton.X - sumW - MathF.Round(14f * s);
        spriteBatch.DrawOutlinedString(font, summary, new Vector2(sumX, layout.Window.Y + MathF.Round(13f * s)), UiPalette.TextMuted, outline, 1, UiMetrics.BodyScale);
        float titleX = layout.Window.X + MathF.Round(16f * s);
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("codex.title"), titleX, layout.Window.Y, sumX - titleX - UiMetrics.Space2, s);

        for (int t = 0; t < 4; t++)
        {
            CodexModalTab tab = (CodexModalTab)t;
            string tabKey = tab switch
            {
                CodexModalTab.Bestiary => "codex.tab.bestiary",
                CodexModalTab.Biomes => "codex.tab.biomes",
                CodexModalTab.Compendium => "codex.tab.compendium",
                CodexModalTab.Achievements => "codex.tab.achievements",
                _ => "codex.tab.bestiary",
            };
            RectangleF rect = layout.GetTabRect(tab);
            UiButton.DrawLabel(spriteBatch, font, GameText.Get(tabKey), in rect, UiButton.Resolve(in rect, mouse, pointerDown));
        }
    }
}
