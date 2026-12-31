// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Common.Frames;

/// <summary>Shared fixed frame chrome and responsive layout across standalone player modals (Inventory, Character, Crafting, Skills).</summary>
internal static class PlayerModalTabs
{
    private const float CharacterPanelW = 568f;
    private const float CharacterPanelH = 516f;

    private const float CraftingPanelW = 720f;
    private const float CraftingPanelH = 560f;

    private const float SkillsPanelW = 760f;
    private const float SkillsPanelH = 500f;

    /// <summary>Computes the compact Crafting Workshop window layout.</summary>
    public static PlayerModalLayout ComputeCraftingLayout(int viewportWidth, int viewportHeight) =>
        ComputeFixedPanelLayout(viewportWidth, viewportHeight, CraftingPanelW, CraftingPanelH, UiMetrics.WindowInset, UiMetrics.WindowContentTop, UiMetrics.WindowInset);

    /// <summary>Computes the compact Class Skills window layout harmonized with Inventory and Crafting.</summary>
    public static PlayerModalLayout ComputeSkillsLayout(int viewportWidth, int viewportHeight) =>
        ComputeFixedPanelLayout(viewportWidth, viewportHeight, SkillsPanelW, SkillsPanelH, UiMetrics.WindowInset, UiMetrics.WindowContentTop, UiMetrics.WindowInset);

    private static PlayerModalLayout ComputeFixedPanelLayout(
        int viewportWidth,
        int viewportHeight,
        float basePanelW,
        float basePanelH,
        float baseSidePad,
        float baseHeaderH,
        float baseBottomPad)
    {
        float fitW = viewportWidth > 0 ? MathF.Max(0.5f, (viewportWidth - 32f) / basePanelW) : 1f;
        float fitH = viewportHeight > 0 ? MathF.Max(0.5f, (viewportHeight - 32f) / basePanelH) : 1f;
        float scale = Math.Clamp(MathF.Min(fitW, fitH), UiMetrics.CaptionScale, 1.0f);
        const float textScale = 1.0f;

        float panelW = MathF.Round(basePanelW * scale);
        float panelH = MathF.Round(basePanelH * scale);
        float sidePad = MathF.Round(baseSidePad * scale);
        float headerBandH = MathF.Round(baseHeaderH * scale);
        float bottomPad = MathF.Round(baseBottomPad * scale);
        float contentW = panelW - (sidePad * 2f);
        float contentH = panelH - headerBandH - bottomPad;

        float ox = MathF.Floor((viewportWidth - panelW) * 0.5f);
        float oy = MathF.Max(8f, MathF.Floor((viewportHeight - panelH) * 0.5f));

        return new PlayerModalLayout(
            scale,
            textScale,
            ox,
            oy,
            panelW,
            panelH,
            ox + sidePad,
            oy + headerBandH,
            contentW,
            contentH);
    }

    /// <summary>Computes the character window layout.</summary>
    public static PlayerModalLayout ComputeCompactLayout(int viewportWidth, int viewportHeight) =>
        ComputeFixedPanelLayout(viewportWidth, viewportHeight, CharacterPanelW, CharacterPanelH, UiMetrics.WindowInset, UiMetrics.WindowContentTop, UiMetrics.WindowInset);

    public static bool HasClassSkills(IWorldCombatView combat, List<SkillDefinition> scratch)
    {
        SkillCatalog.CollectCharacterSkills(
            combat.Growth.UnlockedSkillMask,
            scratch,
            combat.Growth.RaceId,
            combat.Skills?.Current);
        return scratch.Count > 0;
    }

    public static bool ContainsWindow(in PlayerModalLayout layout, Vector2 mousePos) =>
        mousePos.X >= layout.Ox &&
        mousePos.X <= layout.Ox + layout.PanelW &&
        mousePos.Y >= layout.Oy &&
        mousePos.Y <= layout.Oy + layout.PanelH;

    /// <summary>The whole window of <paramref name="layout"/>, for the shared frame.</summary>
    public static RectangleF WindowRect(in PlayerModalLayout layout) => new(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH);

    /// <summary>The back-to-bag button, left of the frame's close cross.</summary>
    public static RectangleF GetBackToInventoryButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float w = MathF.Round(104f * s);
        float h = MathF.Round(26f * s);
        RectangleF close = UiWindowFrame.CloseRect(WindowRect(in layout), s);
        return new RectangleF(close.X - MathF.Round(8f * s) - w, layout.Oy + MathF.Round(8f * s), w, h);
    }

    public static void DrawBackToInventorySkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in PlayerModalLayout layout,
        Vector2? mouseScreenPos,
        bool pointerDown = false)
    {
        RectangleF backBtn = GetBackToInventoryButtonRect(in layout);
        UiButton.Draw(spriteBatch, skin, in backBtn, UiButtonKind.Secondary, UiButton.Resolve(in backBtn, mouseScreenPos, pointerDown));
    }

    /// <summary>Draws the back chevron at the left of the back-to-bag button.</summary>
    public static void DrawBackToInventoryGeometry(GeometryBatch batch, in PlayerModalLayout layout)
    {
        RectangleF backBtn = GetBackToInventoryButtonRect(in layout);
        float size = MathF.Round(backBtn.Height * 0.42f);
        UiGlyphs.DrawChevron(batch, new Vector2(backBtn.X + MathF.Round(14f * layout.Scale), backBtn.Y + (backBtn.Height * 0.5f)), size, pointsLeft: true, UiPalette.TextPrimary);
    }

    public static void DrawBackToInventoryText(
        SpriteBatch spriteBatch,
        BitmapFont uiFont,
        in PlayerModalLayout layout)
    {
        RectangleF backBtn = GetBackToInventoryButtonRect(in layout);
        UiText.DrawCenteredTruncatedText(
            spriteBatch,
            uiFont,
            Abstractions.Localization.GameText.Get("character.back_to_inventory"),
            in backBtn,
            backBtn.Width - MathF.Round(24f * layout.Scale),
            UiPalette.TextPrimary,
            UiPalette.TextOutline,
            UiMetrics.BodyScale);
    }
}
