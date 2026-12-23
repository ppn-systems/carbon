// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

/// <summary>Shared fixed frame chrome and responsive layout across standalone player modals (Inventory, Character, Crafting, Skills).</summary>
internal static class PlayerModalTabs
{
    private const float BaseSlotSize = 76f;
    private const float BaseSlotGap = 8f;
    private const float BaseSidePad = 24f;
    private const float BaseHeaderBandH = 40f;
    private const float BaseDollStageH = 228f;
    private const float BaseSectionGap = 12f;
    private const float BaseHotbarGap = 18f;
    private const float BaseBottomPad = 20f;

    private const float CompactSlotSize = 56f;
    private const float CompactSlotGap = 5f;
    private const float CompactSidePad = 18f;
    private const float CompactHeaderBandH = 38f;
    private const float CompactDollStageH = 192f;
    private const float CompactSectionGap = 10f;
    private const float CompactHotbarGap = 14f;
    private const float CompactBottomPad = 16f;

    private const float CraftingPanelW = 640f;
    private const float CraftingPanelH = 496f;
    private const float CraftingSidePad = 14f;
    private const float CraftingHeaderBandH = 36f;
    private const float CraftingBottomPad = 14f;

    private const float SkillsPanelW = 676f;
    private const float SkillsPanelH = 500f;

    /// <summary>Computes the compact Crafting Workshop window layout (~25% smaller than <see cref="ComputeLayout"/>).</summary>
    public static PlayerModalLayout ComputeCraftingLayout(int viewportWidth, int viewportHeight) =>
        ComputeFixedPanelLayout(viewportWidth, viewportHeight, CraftingPanelW, CraftingPanelH, CraftingSidePad, CraftingHeaderBandH, CraftingBottomPad);

    /// <summary>Computes the compact Class Skills window layout harmonized with Inventory and Crafting.</summary>
    public static PlayerModalLayout ComputeSkillsLayout(int viewportWidth, int viewportHeight) =>
        ComputeFixedPanelLayout(viewportWidth, viewportHeight, SkillsPanelW, SkillsPanelH, CraftingSidePad, CraftingHeaderBandH, CraftingBottomPad);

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
        const float titleScale = 1.15f;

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
            titleScale,
            ox,
            oy,
            panelW,
            panelH,
            ox + sidePad,
            oy + headerBandH,
            contentW,
            contentH);
    }

    public static PlayerModalLayout ComputeCompactLayout(int viewportWidth, int viewportHeight) =>
        ComputeInventoryLayout(viewportWidth, viewportHeight, showCreativeCatalog: false);

    /// <summary>
    /// Computes the Bag/Armor window layout, expanding cleanly (<c>644x504</c> unscaled) in Creative Mode for the
    /// right-hand scrollbar and Destroy-Item gutter while keeping <see cref="PlayerModalLayout.ContentW"/> fixed
    /// for all 9 hotbar/catalog columns and reserving top headroom for protruding Minecraft tabs (ADR-078).
    /// </summary>
    public static PlayerModalLayout ComputeInventoryLayout(int viewportWidth, int viewportHeight, bool showCreativeCatalog)
    {
        const float unscaledLeftContentW = (9f * CompactSlotSize) + (8f * CompactSlotGap); // 544
        float unscaledPanelW = showCreativeCatalog
            ? (CompactSidePad * 2f) + unscaledLeftContentW + Inventory.CreativeCatalogLayout.BaseRightGutter // 644
            : unscaledLeftContentW + (CompactSidePad * 2f); // 580
        const float unscaledBagH = (3f * CompactSlotSize) + (2f * CompactSlotGap); // 178
        const float unscaledContentH = CompactDollStageH + CompactSectionGap + unscaledBagH + CompactHotbarGap + CompactSlotSize; // 450
        const float unscaledPanelH = CompactHeaderBandH + unscaledContentH + CompactBottomPad; // 504
        float unscaledTotalH = showCreativeCatalog
            ? unscaledPanelH + Inventory.CreativeCatalogLayout.BaseTabProtrude
            : unscaledPanelH;

        float fitW = viewportWidth > 0 ? MathF.Max(0.45f, (viewportWidth - 32f) / unscaledPanelW) : 1f;
        float fitH = viewportHeight > 0 ? MathF.Max(0.45f, (viewportHeight - 32f) / unscaledTotalH) : 1f;
        float scale = Math.Clamp(MathF.Min(fitW, fitH), UiMetrics.CaptionScale, 1.0f);
        const float textScale = 1.0f;
        const float titleScale = 1.15f;

        float slotSize = MathF.Round(CompactSlotSize * scale);
        float slotGap = MathF.Round(CompactSlotGap * scale);
        float contentW = (9f * slotSize) + (8f * slotGap);
        float sidePad = MathF.Round(CompactSidePad * scale);
        float panelW = showCreativeCatalog
            ? contentW + (sidePad * 2f) + MathF.Round(Inventory.CreativeCatalogLayout.BaseRightGutter * scale)
            : contentW + (sidePad * 2f);

        float headerBandH = MathF.Round(CompactHeaderBandH * scale);
        float dollH = MathF.Round(CompactDollStageH * scale);
        float sectionGap = MathF.Round(CompactSectionGap * scale);
        float bagH = (3f * slotSize) + (2f * slotGap);
        float hotbarGap = MathF.Round(CompactHotbarGap * scale);
        float contentH = dollH + sectionGap + bagH + hotbarGap + slotSize;
        float bottomPad = MathF.Round(CompactBottomPad * scale);
        float panelH = headerBandH + contentH + bottomPad;

        float ox = MathF.Floor((viewportWidth - panelW) * 0.5f);
        float minTop = showCreativeCatalog
            ? MathF.Round((Inventory.CreativeCatalogLayout.BaseTabProtrude + 8f) * scale)
            : 8f;
        float oy = showCreativeCatalog
            ? MathF.Max(minTop, MathF.Floor((viewportHeight - panelH + minTop) * 0.5f))
            : MathF.Max(8f, MathF.Floor((viewportHeight - panelH) * 0.5f));

        return new PlayerModalLayout(
            scale,
            textScale,
            titleScale,
            ox,
            oy,
            panelW,
            panelH,
            ox + sidePad,
            oy + headerBandH,
            contentW,
            contentH);
    }

    public static PlayerModalLayout ComputeLayout(int viewportWidth, int viewportHeight)
    {
        const float unscaledContentW = (9f * BaseSlotSize) + (8f * BaseSlotGap); // 748
        const float unscaledPanelW = unscaledContentW + (BaseSidePad * 2f); // 796
        const float unscaledBagH = (3f * BaseSlotSize) + (2f * BaseSlotGap); // 244
        const float unscaledContentH = BaseDollStageH + BaseSectionGap + unscaledBagH + BaseHotbarGap + BaseSlotSize; // 578
        const float unscaledPanelH = BaseHeaderBandH + unscaledContentH + BaseBottomPad; // 638

        float fitW = viewportWidth > 0 ? MathF.Max(0.5f, (viewportWidth - 32f) / unscaledPanelW) : 1f;
        float fitH = viewportHeight > 0 ? MathF.Max(0.5f, (viewportHeight - 32f) / unscaledPanelH) : 1f;
        float scale = Math.Clamp(MathF.Min(fitW, fitH), UiMetrics.CaptionScale, 1.35f);
        float textScale = scale >= 1.18f ? 1.25f : 1.0f;
        float titleScale = textScale * 1.25f;

        float slotSize = MathF.Round(BaseSlotSize * scale);
        float slotGap = MathF.Round(BaseSlotGap * scale);
        float contentW = (9f * slotSize) + (8f * slotGap);
        float sidePad = MathF.Round(BaseSidePad * scale);
        float panelW = contentW + (sidePad * 2f);

        float headerBandH = MathF.Round(BaseHeaderBandH * scale);
        float dollH = MathF.Round(BaseDollStageH * scale);
        float sectionGap = MathF.Round(BaseSectionGap * scale);
        float bagH = (3f * slotSize) + (2f * slotGap);
        float hotbarGap = MathF.Round(BaseHotbarGap * scale);
        float contentH = dollH + sectionGap + bagH + hotbarGap + slotSize;
        float bottomPad = MathF.Round(BaseBottomPad * scale);
        float panelH = headerBandH + contentH + bottomPad;

        float ox = MathF.Floor((viewportWidth - panelW) * 0.5f);
        float oy = MathF.Max(8f, MathF.Floor((viewportHeight - panelH) * 0.5f));

        return new PlayerModalLayout(
            scale,
            textScale,
            titleScale,
            ox,
            oy,
            panelW,
            panelH,
            ox + sidePad,
            oy + headerBandH,
            contentW,
            contentH);
    }

    public static bool HasClassSkills(IWorldCombatView world, List<SkillDefinition> scratch)
    {
        SkillCatalog.CollectCharacterSkills(
            world.LocalPlayerClass,
            world.LocalCharacterTraits,
            world.LocalUnlockedSkillMask,
            scratch,
            world.LocalPlayerRaceId,
            world.Skills?.Current);
        return scratch.Count > 0;
    }

    public static bool ContainsWindow(in PlayerModalLayout layout, Vector2 mousePos) =>
        mousePos.X >= layout.Ox &&
        mousePos.X <= layout.Ox + layout.PanelW &&
        mousePos.Y >= layout.Oy &&
        mousePos.Y <= layout.Oy + layout.PanelH;

    public static void DrawWindowChromeSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in PlayerModalLayout layout) =>
        skin.DrawWindow(
            spriteBatch,
            new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH),
            UiPalette.BorderOuter,
            bodyAlpha: 248);

    public static void DrawWindowChromeText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in PlayerModalLayout layout,
        string headerTitle,
        string? rightBadge = null,
        bool highlightBadge = false,
        float rightReservedWidth = 0f)
    {
        ColorRgba black = UiPalette.TextOutline;
        spriteBatch.DrawOutlinedString(
            font,
            headerTitle,
            new Vector2(layout.ContentX, layout.Oy + MathF.Round(10f * layout.Scale)),
            UiPalette.TextWarm,
            black,
            1,
            layout.TitleScale);

        if (!string.IsNullOrEmpty(rightBadge))
        {
            TextMeasureOutcome badgeSize = font.MeasureString(rightBadge, TextLayoutOptions.Default, layout.TextScale);
            float bx = layout.ContentX + layout.ContentW - rightReservedWidth - badgeSize.Width;
            float by = layout.Oy + MathF.Round(13f * layout.Scale);
            spriteBatch.DrawOutlinedString(
                font,
                rightBadge,
                new Vector2(bx, by),
                highlightBadge ? UiPalette.TextWarm : UiPalette.TextMuted,
                black,
                1,
                layout.TextScale);
        }
    }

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
        NineSliceUiSkin.DrawCenteredTruncatedText(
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
