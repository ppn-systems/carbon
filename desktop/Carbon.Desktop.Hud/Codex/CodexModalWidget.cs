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
/// 4-tab <c>[J]</c> Codex &amp; Cosmetic Wardrobe shell coordinating <see cref="CodexBestiaryPage"/>,
/// <see cref="CodexAtlasPage"/>, <see cref="CodexCompendiumPage"/>, and <see cref="CodexWardrobePage"/> (ADR-079, SRP).
/// </summary>
internal sealed class CodexModalWidget
{
    private readonly CodexBestiaryPage _bestiaryPage = new();
    private readonly CodexCompendiumPage _compendiumPage = new();
    private readonly CodexWardrobePage _wardrobePage = new();
    private readonly CodexAtlasPage _atlasPage = new();

    /// <summary>Renders the full Codex &amp; Cosmetic Wardrobe modal.</summary>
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
        float animTime)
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
                _compendiumPage.Prepare(world);
                break;
            case CodexModalTab.Wardrobe:
                _wardrobePage.Prepare(world, state);
                break;
            case CodexModalTab.Biomes:
            default:
                break;
        }

        // 1. Nine-slice frame, tabs & panels
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        skin.DrawWindow(spriteBatch, layout.Window, UiPalette.BorderOuter, bodyAlpha: 246);

        bool hoverClose = mouse.HasValue && layout.CloseButton.Contains(mouse.Value);
        skin.DrawButton(spriteBatch, layout.CloseButton, hoverClose ? UiPalette.DangerHoverFill : UiPalette.DangerFill, UiPalette.DangerBorder);

        for (int t = 0; t < 4; t++)
        {
            CodexModalTab tab = (CodexModalTab)t;
            RectangleF tabRect = layout.GetTabRect(tab);
            bool active = state.ActiveTab == tab;
            bool hover = mouse.HasValue && tabRect.Contains(mouse.Value);
            ColorRgba fill = active ? UiPalette.ConfirmFill : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill);
            ColorRgba border = active ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle;
            skin.DrawButton(spriteBatch, in tabRect, fill, border);
        }

        skin.DrawCard(spriteBatch, layout.LeftPane, UiPalette.BorderSubtle, bodyAlpha: 224);
        skin.DrawCard(spriteBatch, layout.RightPane, UiPalette.BorderSubtle, bodyAlpha: 224);

        switch (state.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                _bestiaryPage.DrawSkin(spriteBatch, skin, in layout, state, mouse);
                break;
            case CodexModalTab.Biomes:
                CodexAtlasPage.DrawSkin(spriteBatch, skin, in layout, state, mouse);
                break;
            case CodexModalTab.Compendium:
                _compendiumPage.DrawSkin(spriteBatch, skin, in layout, state, mouse);
                break;
            case CodexModalTab.Wardrobe:
                _wardrobePage.DrawSkin(spriteBatch, skin, in layout, state, codex, isCreative, mouse);
                break;
            default:
                break;
        }

        spriteBatch.End();

        // 2. Vector geometry
        geometryBatch.Begin(screenProj);
        DrawCloseCross(geometryBatch, layout.CloseButton, layout.Scale);
        switch (state.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                _bestiaryPage.DrawGeometry(geometryBatch, in layout, state, codex, art, isCreative, animTime);
                break;
            case CodexModalTab.Biomes:
                CodexAtlasPage.DrawGeometry(geometryBatch, in layout, codex, art, isCreative);
                break;
            case CodexModalTab.Compendium:
                _compendiumPage.DrawGeometry(geometryBatch, in layout, state, codex, art, isCreative);
                break;
            case CodexModalTab.Wardrobe:
                _wardrobePage.DrawGeometry(geometryBatch, in layout, state, world, codex, art, isCreative, animTime);
                break;
            default:
                break;
        }

        geometryBatch.End();

        // 3. Text layer
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawChromeText(spriteBatch, font, in layout, state, world, codex, isCreative);
        switch (state.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                _bestiaryPage.DrawText(spriteBatch, font, in layout, state, codex, isCreative);
                break;
            case CodexModalTab.Biomes:
                _atlasPage.DrawText(spriteBatch, font, in layout, state, world, codex, isCreative);
                break;
            case CodexModalTab.Compendium:
                _compendiumPage.DrawText(spriteBatch, font, in layout, state, codex, isCreative);
                break;
            case CodexModalTab.Wardrobe:
                _wardrobePage.DrawText(spriteBatch, font, in layout, state, codex, isCreative);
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
        ICodexSession actions,
        int viewportWidth,
        int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(actions);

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
            case CodexModalTab.Wardrobe:
                _wardrobePage.HandleClick(mousePos, in layout, state, world, actions);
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
            CodexModalTab.Wardrobe => _wardrobePage.HandleScroll(step, mousePos, in layout, state, world),
            CodexModalTab.Biomes or _ => false,
        };
    }

    private static void DrawChromeText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in CodexModalLayout layout,
        CodexModalState state,
        IWorldReadModel world,
        CodexView codex,
        bool isCreative)
    {
        float s = layout.Scale;
        ColorRgba outline = new(8, 10, 16, 255);
        spriteBatch.DrawOutlinedString(font, GameText.Get("codex.title"), new Vector2(layout.Window.X + MathF.Round(16f * s), layout.Window.Y + MathF.Round(13f * s)), UiPalette.TextWarm, outline, 1, 1f);

        int totalMonsters = Math.Max(1, world.Monsters.Current.Count);
        int foundMonsters = isCreative ? totalMonsters : Math.Min(totalMonsters, codex.DiscoveredMonsterCount);
        int foundBiomes = isCreative ? CodexAtlasPage.TotalBiomes : BitOperations.PopCount(codex.DiscoveredBiomeMask);
        string summary = GameText.Format("codex.summary", new TextArg("monsters", foundMonsters), new TextArg("monsters_total", totalMonsters), new TextArg("biomes", foundBiomes), new TextArg("biomes_total", CodexAtlasPage.TotalBiomes));
        float sumW = font.MeasureString(summary, TextLayoutOptions.Default, 0.90f).Width;
        spriteBatch.DrawOutlinedString(font, summary, new Vector2(layout.CloseButton.X - sumW - MathF.Round(14f * s), layout.Window.Y + MathF.Round(15f * s)), UiPalette.TextMuted, outline, 1, 0.90f);

        for (int t = 0; t < 4; t++)
        {
            CodexModalTab tab = (CodexModalTab)t;
            string tabKey = tab switch
            {
                CodexModalTab.Bestiary => "codex.tab.bestiary",
                CodexModalTab.Biomes => "codex.tab.biomes",
                CodexModalTab.Compendium => "codex.tab.compendium",
                CodexModalTab.Wardrobe => "codex.tab.wardrobe",
                _ => "codex.tab.bestiary",
            };
            RectangleF rect = layout.GetTabRect(tab);
            NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get(tabKey), in rect, rect.Width - 10f, state.ActiveTab == tab ? UiPalette.TextWarm : UiPalette.TextPrimary, outline, 0.92f);
        }
    }

    private static void DrawCloseCross(GeometryBatch batch, RectangleF rect, float scale)
    {
        float inset = MathF.Round(7f * scale);
        Vector2 tl = new(rect.X + inset, rect.Y + inset);
        Vector2 br = new(rect.Right - inset, rect.Bottom - inset);
        Vector2 tr = new(rect.Right - inset, rect.Y + inset);
        Vector2 bl = new(rect.X + inset, rect.Bottom - inset);
        ColorRgba col = UiPalette.TextPrimary;
        batch.DrawLine(tl, br, col, 2f);
        batch.DrawLine(tr, bl, col, 2f);
    }
}
