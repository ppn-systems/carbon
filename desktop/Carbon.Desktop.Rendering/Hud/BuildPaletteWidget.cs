// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Desktop.Rendering.VectorArt.Animation;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.Hud;

/// <summary>
/// RimWorld-style Architect Build Palette docked above the hotbar (<c>[B]</c>, ADR-046): groups every structure
/// definition in the synced catalog by category, shows kit ownership and rotation (<c>[R]</c>), offers drag shapes
/// (<c>1x1</c>, <c>Line</c>, <c>Box</c>, <c>Fill</c>), and provides the <c>Orders</c> tools (Demolish, Repair, Uninstall, No-Roof).
/// </summary>
internal sealed class BuildPaletteWidget
{
    private const float PanelWidth = 660f;
    private const float PanelHeight = 166f;
    private const float BottomOffsetFromViewport = 14f;
    private const float TabHeight = 30f;
    private const float ItemButtonSize = 62f;
    private const float ItemGap = 8f;
    private const float ItemIconScale = 1.35f;
    private const float ControlBarHeight = 28f;
    private const float DrawModeButtonWidth = 76f;
    private const float RotateButtonWidth = 136f;
    private const float CloseButtonSize = 26f;
    private const int CategoryTabCount = 7;

    /// <summary>Gets the distance from the bottom of the canvas to the top edge of the docked palette.</summary>
    internal static float DockedTopFromBottom => BottomOffsetFromViewport + PanelHeight;

    private static readonly StructureCategory[] s_categories =
    [
        StructureCategory.Wall,
        StructureCategory.Door,
        StructureCategory.Floor,
        StructureCategory.Pillar,
        StructureCategory.Station,
        StructureCategory.Furniture,
    ];

    private static readonly BuildDrawMode[] s_drawModes =
    [
        BuildDrawMode.SingleTile,
        BuildDrawMode.Line,
        BuildDrawMode.EmptyRectangle,
        BuildDrawMode.FilledRectangle,
    ];

    private static readonly BuildToolMode[] s_orderTools =
    [
        BuildToolMode.Demolish,
        BuildToolMode.Repair,
        BuildToolMode.Uninstall,
        BuildToolMode.NoRoof,
    ];

    private readonly List<StructureDefinition> _categoryItems = new(16);

    public bool ContainsPoint(Vector2 mousePos, BuildPaletteState state, int viewportWidth, int viewportHeight)
    {
        if (!state.IsOpen || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        RectangleF bounds = ComputePanelBounds(viewportWidth, viewportHeight);
        return Contains(bounds, mousePos);
    }

    public bool TryHandleClick(Vector2 mousePos, IWorldConstructionView world, BuildPaletteState state, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(state);

        if (!state.IsOpen || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        RectangleF panel = ComputePanelBounds(viewportWidth, viewportHeight);
        if (!Contains(panel, mousePos))
        {
            return false;
        }

        // Row 1: Category tabs + Close button
        RectangleF closeRect = new(panel.X + panel.Width - CloseButtonSize - 8f, panel.Y + 8f, CloseButtonSize, CloseButtonSize);
        if (Contains(closeRect, mousePos))
        {
            state.Close();
            return true;
        }

        float tabsLeft = panel.X + 10f;
        float tabsY = panel.Y + 8f;
        float tabsAvailWidth = panel.Width - CloseButtonSize - 24f;
        float tabWidth = MathF.Floor((tabsAvailWidth - ((CategoryTabCount - 1) * 5f)) / CategoryTabCount);
        for (int i = 0; i < CategoryTabCount; i++)
        {
            RectangleF tabRect = new(tabsLeft + (i * (tabWidth + 5f)), tabsY, tabWidth, TabHeight);
            if (Contains(tabRect, mousePos))
            {
                if (i < s_categories.Length)
                {
                    state.SelectCategory(s_categories[i]);
                }
                else
                {
                    state.SelectOrderTool(state.ToolMode is BuildToolMode.Demolish or BuildToolMode.Repair or BuildToolMode.Uninstall or BuildToolMode.NoRoof
                        ? state.ToolMode
                        : BuildToolMode.Demolish);
                }

                return true;
            }
        }

        // Row 2: Structure items OR Order buttons
        float itemsY = panel.Y + 46f;
        if (state.IsOrdersTabSelected)
        {
            float orderWidth = MathF.Floor((panel.Width - 20f - ((s_orderTools.Length - 1) * 8f)) / s_orderTools.Length);
            for (int i = 0; i < s_orderTools.Length; i++)
            {
                RectangleF rect = new(panel.X + 10f + (i * (orderWidth + 8f)), itemsY + 8f, orderWidth, 46f);
                if (Contains(rect, mousePos))
                {
                    state.SelectOrderTool(s_orderTools[i]);
                    return true;
                }
            }
        }
        else if (world.StructureDefinitions is { } catalog)
        {
            CollectCategoryDefinitions(catalog, state.ActiveCategory, _categoryItems);
            float x = panel.X + 10f;
            for (int i = 0; i < _categoryItems.Count; i++)
            {
                RectangleF slotRect = new(x + (i * (ItemButtonSize + ItemGap)), itemsY, ItemButtonSize, ItemButtonSize);
                if (slotRect.X + slotRect.Width > panel.X + panel.Width - 8f)
                {
                    break;
                }

                if (Contains(slotRect, mousePos))
                {
                    state.SelectStructure(_categoryItems[i].Type, _categoryItems[i].Category);
                    return true;
                }
            }
        }

        // Row 3: Draw mode toggles + Rotate button
        float controlsY = panel.Y + panel.Height - ControlBarHeight - 10f;
        for (int i = 0; i < s_drawModes.Length; i++)
        {
            RectangleF modeRect = new(panel.X + 10f + (i * (DrawModeButtonWidth + 6f)), controlsY, DrawModeButtonWidth, ControlBarHeight);
            if (Contains(modeRect, mousePos))
            {
                state.DrawMode = s_drawModes[i];
                state.CancelDrag();
                return true;
            }
        }

        RectangleF rotateRect = new(panel.X + panel.Width - RotateButtonWidth - 10f, controlsY, RotateButtonWidth, ControlBarHeight);
        if (Contains(rotateRect, mousePos))
        {
            state.RotateClockwise();
            return true;
        }

        return true;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        CarbonUiSkin skin,
        IWorldConstructionView construction,
        IWorldInventoryView inventory,
        BuildPaletteState state,
        int viewportWidth,
        int viewportHeight,
        Vector2? mousePos)
    {
        if (!state.IsOpen || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        RectangleF panel = ComputePanelBounds(viewportWidth, viewportHeight);
        skin.DrawCard(spriteBatch, in panel, CarbonUiPalette.BorderOuter, bodyAlpha: 244);

        // Close button
        RectangleF closeRect = new(panel.X + panel.Width - CloseButtonSize - 8f, panel.Y + 8f, CloseButtonSize, CloseButtonSize);
        skin.DrawButton(spriteBatch, in closeRect, CarbonUiPalette.DangerFill, CarbonUiPalette.DangerBorder);

        // Category tabs
        float tabsLeft = panel.X + 10f;
        float tabsY = panel.Y + 8f;
        float tabsAvailWidth = panel.Width - CloseButtonSize - 24f;
        float tabWidth = MathF.Floor((tabsAvailWidth - ((CategoryTabCount - 1) * 5f)) / CategoryTabCount);
        for (int i = 0; i < CategoryTabCount; i++)
        {
            RectangleF tabRect = new(tabsLeft + (i * (tabWidth + 5f)), tabsY, tabWidth, TabHeight);
            bool active = i < s_categories.Length ? (!state.IsOrdersTabSelected && state.ActiveCategory == s_categories[i]) : state.IsOrdersTabSelected;
            bool hovered = mousePos is { } mp && Contains(tabRect, mp);
            ColorRgba fill = active ? CarbonUiPalette.SlotSelectedFill : (hovered ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill);
            ColorRgba border = active ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle;
            skin.DrawButton(spriteBatch, in tabRect, fill, border);
        }

        // Row 2: Structure items or Order buttons
        float itemsY = panel.Y + 46f;
        if (state.IsOrdersTabSelected)
        {
            float orderWidth = MathF.Floor((panel.Width - 20f - ((s_orderTools.Length - 1) * 8f)) / s_orderTools.Length);
            for (int i = 0; i < s_orderTools.Length; i++)
            {
                RectangleF rect = new(panel.X + 10f + (i * (orderWidth + 8f)), itemsY + 8f, orderWidth, 46f);
                bool active = state.ToolMode == s_orderTools[i];
                bool hovered = mousePos is { } mp && Contains(rect, mp);
                ColorRgba fill = active ? CarbonUiPalette.SlotSelectedFill : (hovered ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill);
                ColorRgba border = active ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle;
                skin.DrawButton(spriteBatch, in rect, fill, border);
            }
        }
        else if (construction.StructureDefinitions is { } catalog)
        {
            CollectCategoryDefinitions(catalog, state.ActiveCategory, _categoryItems);
            float x = panel.X + 10f;
            for (int i = 0; i < _categoryItems.Count; i++)
            {
                RectangleF slotRect = new(x + (i * (ItemButtonSize + ItemGap)), itemsY, ItemButtonSize, ItemButtonSize);
                if (slotRect.X + slotRect.Width > panel.X + panel.Width - 8f)
                {
                    break;
                }

                StructureDefinition def = _categoryItems[i];
                bool selected = state.ToolMode == BuildToolMode.Place && state.SelectedStructure == def.Type;
                bool hovered = mousePos is { } mp && Contains(slotRect, mp);
                bool hasHammer = HasRequiredHammer(inventory, def.ToolTier);
                ColorRgba fill = selected ? CarbonUiPalette.SlotSelectedFill : (hovered ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill);
                ColorRgba border = selected
                    ? CarbonUiPalette.BorderActive
                    : (hasHammer ? CarbonUiPalette.BorderSubtle : CarbonUiPalette.DangerBorder);
                skin.DrawSlot(spriteBatch, in slotRect, fill, border);
            }
        }

        // Row 3: Draw mode buttons + Rotate button
        float controlsY = panel.Y + panel.Height - ControlBarHeight - 10f;
        for (int i = 0; i < s_drawModes.Length; i++)
        {
            RectangleF modeRect = new(panel.X + 10f + (i * (DrawModeButtonWidth + 6f)), controlsY, DrawModeButtonWidth, ControlBarHeight);
            bool active = state.DrawMode == s_drawModes[i];
            bool hovered = mousePos is { } mp && Contains(modeRect, mp);
            skin.DrawButton(
                spriteBatch,
                in modeRect,
                active ? CarbonUiPalette.SlotSelectedFill : (hovered ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill),
                active ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);
        }

        RectangleF rotateRect = new(panel.X + panel.Width - RotateButtonWidth - 10f, controlsY, RotateButtonWidth, ControlBarHeight);
        bool rotateHovered = mousePos is { } rmp && Contains(rotateRect, rmp);
        skin.DrawButton(spriteBatch, in rotateRect, rotateHovered ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill, CarbonUiPalette.BorderSubtle);
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldConstructionView construction,
        IWorldInventoryView inventory,
        IVectorArtStore? art,
        BuildPaletteState state,
        int viewportWidth,
        int viewportHeight)
    {
        if (!state.IsOpen || state.IsOrdersTabSelected || construction.StructureDefinitions is not { } catalog || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        RectangleF panel = ComputePanelBounds(viewportWidth, viewportHeight);
        float itemsY = panel.Y + 46f;
        float x = panel.X + 10f;
        float iconSize = 32f * ItemIconScale;
        CollectCategoryDefinitions(catalog, state.ActiveCategory, _categoryItems);
        BonePose pose = BonePose.Identity;

        for (int i = 0; i < _categoryItems.Count; i++)
        {
            RectangleF slotRect = new(x + (i * (ItemButtonSize + ItemGap)), itemsY, ItemButtonSize, ItemButtonSize);
            if (slotRect.X + slotRect.Width > panel.X + panel.Width - 8f)
            {
                break;
            }

            StructureDefinition def = _categoryItems[i];
            bool hasHammer = HasRequiredHammer(inventory, def.ToolTier);
            byte alpha = hasHammer ? (byte)255 : (byte)110;
            if (art is not null && art.TryGetStructure((byte)def.Type, out CompiledStructureArt? structArt) && structArt.Shapes.Length > 0)
            {
                Vector2 origin = new(slotRect.X + ((slotRect.Width - iconSize) * 0.5f), slotRect.Y + ((slotRect.Height - iconSize) * 0.5f));
                CompiledVectorShape[] shapes = structArt.Shapes;
                for (int s = 0; s < shapes.Length; s++)
                {
                    VectorRigRenderer.DrawShapeAt(batch, in shapes[s], in pose, origin, ItemIconScale, ItemIconScale, hitFlash: 0f, alpha: alpha);
                }
            }
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldConstructionView construction,
        IWorldInventoryView inventory,
        BuildPaletteState state,
        int viewportWidth,
        int viewportHeight)
    {
        if (!state.IsOpen || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        RectangleF panel = ComputePanelBounds(viewportWidth, viewportHeight);

        RectangleF closeRect = new(panel.X + panel.Width - CloseButtonSize - 8f, panel.Y + 8f, CloseButtonSize, CloseButtonSize);
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, "X", in closeRect, CarbonUiPalette.TextPrimary, CarbonUiPalette.TextOutline, 0.95f);

        float tabsLeft = panel.X + 10f;
        float tabsY = panel.Y + 8f;
        float tabsAvailWidth = panel.Width - CloseButtonSize - 24f;
        float tabWidth = MathF.Floor((tabsAvailWidth - ((CategoryTabCount - 1) * 5f)) / CategoryTabCount);
        for (int i = 0; i < CategoryTabCount; i++)
        {
            RectangleF tabRect = new(tabsLeft + (i * (tabWidth + 5f)), tabsY, tabWidth, TabHeight);
            string label = i < s_categories.Length ? GameText.Get(CategoryKey(s_categories[i])) : GameText.Get("build.palette.cat.orders");
            bool active = i < s_categories.Length ? (!state.IsOrdersTabSelected && state.ActiveCategory == s_categories[i]) : state.IsOrdersTabSelected;
            ColorRgba color = active ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextPrimary;
            string fitted = CarbonUiSkin.TruncateToWidth(font, label, tabRect.Width - 6f, 0.90f);
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, fitted, in tabRect, color, CarbonUiPalette.TextOutline, 0.90f);
        }

        float itemsY = panel.Y + 46f;
        if (state.IsOrdersTabSelected)
        {
            float orderWidth = MathF.Floor((panel.Width - 20f - ((s_orderTools.Length - 1) * 8f)) / s_orderTools.Length);
            for (int i = 0; i < s_orderTools.Length; i++)
            {
                RectangleF rect = new(panel.X + 10f + (i * (orderWidth + 8f)), itemsY + 8f, orderWidth, 46f);
                string label = CarbonUiSkin.TruncateToWidth(font, GameText.Get(OrderKey(s_orderTools[i])), rect.Width - 10f, 0.95f);
                ColorRgba color = state.ToolMode == s_orderTools[i] ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextPrimary;
                CarbonUiSkin.DrawCenteredText(spriteBatch, font, label, in rect, color, CarbonUiPalette.TextOutline, 0.95f);
            }
        }
        else if (construction.StructureDefinitions is { } catalog)
        {
            CollectCategoryDefinitions(catalog, state.ActiveCategory, _categoryItems);
            float x = panel.X + 10f;
            for (int i = 0; i < _categoryItems.Count; i++)
            {
                RectangleF slotRect = new(x + (i * (ItemButtonSize + ItemGap)), itemsY, ItemButtonSize, ItemButtonSize);
                if (slotRect.X + slotRect.Width > panel.X + panel.Width - 8f)
                {
                    break;
                }

                StructureDefinition def = _categoryItems[i];
                if (!HasRequiredHammer(inventory, def.ToolTier))
                {
                    byte requiredTier = ItemRules.RequiredBuildToolTier(def.ToolTier);
                    string needHammer = CarbonUiSkin.TruncateToWidth(font, GameText.Format("build.palette.need_hammer", new TextArg("tier", requiredTier)), slotRect.Width - 6f, 0.72f);
                    CarbonUiSkin.DrawCenteredText(spriteBatch, font, needHammer, new RectangleF(slotRect.X, slotRect.Y + slotRect.Height - 16f, slotRect.Width, 14f), CarbonUiPalette.DangerBorder, CarbonUiPalette.TextOutline, 0.72f);
                }
            }
        }

        float controlsY = panel.Y + panel.Height - ControlBarHeight - 10f;
        for (int i = 0; i < s_drawModes.Length; i++)
        {
            RectangleF modeRect = new(panel.X + 10f + (i * (DrawModeButtonWidth + 6f)), controlsY, DrawModeButtonWidth, ControlBarHeight);
            string label = CarbonUiSkin.TruncateToWidth(font, GameText.Get(DrawModeKey(s_drawModes[i])), modeRect.Width - 8f, 0.85f);
            ColorRgba color = state.DrawMode == s_drawModes[i] ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextPrimary;
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, label, in modeRect, color, CarbonUiPalette.TextOutline, 0.85f);
        }

        RectangleF rotateRect = new(panel.X + panel.Width - RotateButtonWidth - 10f, controlsY, RotateButtonWidth, ControlBarHeight);
        string dir = GameText.Get(DirectionKey(state.Rotation));
        string rotLabel = CarbonUiSkin.TruncateToWidth(font, GameText.Format("build.palette.rotate", new TextArg("dir", dir)), rotateRect.Width - 8f, 0.85f);
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, rotLabel, in rotateRect, CarbonUiPalette.TextPrimary, CarbonUiPalette.TextOutline, 0.85f);
    }

    internal static RectangleF ComputePanelBounds(int viewportWidth, int viewportHeight)
    {
        float width = MathF.Min(PanelWidth, MathF.Max(320f, viewportWidth - 24f));
        float x = MathF.Floor((viewportWidth - width) * 0.5f);
        float y = MathF.Max(8f, viewportHeight - BottomOffsetFromViewport - PanelHeight);
        return new RectangleF(x, y, width, PanelHeight);
    }

    internal static bool HasRequiredHammer(IWorldInventoryView world, byte structureToolTier)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        return world.Items.Rules.HasBuildToolForTier(slots, structureToolTier);
    }

    private static void CollectCategoryDefinitions(StructureCatalog catalog, StructureCategory category, List<StructureDefinition> output)
    {
        output.Clear();
        IReadOnlyList<StructureDefinition> defs = catalog.Definitions;
        for (int i = 0; i < defs.Count; i++)
        {
            if (defs[i].Category == category)
            {
                output.Add(defs[i]);
            }
        }
    }

    private static string CategoryKey(StructureCategory category) => category switch
    {
        StructureCategory.Wall => "build.palette.cat.wall",
        StructureCategory.Door => "build.palette.cat.door",
        StructureCategory.Floor => "build.palette.cat.floor",
        StructureCategory.Pillar => "build.palette.cat.pillar",
        StructureCategory.Station => "build.palette.cat.station",
        StructureCategory.Furniture => "build.palette.cat.furniture",
        StructureCategory.None or _ => "build.palette.cat.wall",
    };

    private static string DrawModeKey(BuildDrawMode mode) => mode switch
    {
        BuildDrawMode.SingleTile => "build.palette.draw.single",
        BuildDrawMode.Line => "build.palette.draw.line",
        BuildDrawMode.EmptyRectangle => "build.palette.draw.empty_rect",
        BuildDrawMode.FilledRectangle => "build.palette.draw.filled_rect",
        _ => "build.palette.draw.single",
    };

    private static string OrderKey(BuildToolMode mode) => mode switch
    {
        BuildToolMode.Demolish => "build.palette.order.demolish",
        BuildToolMode.Repair => "build.palette.order.repair",
        BuildToolMode.Uninstall => "build.palette.order.uninstall",
        BuildToolMode.NoRoof => "build.palette.order.no_roof",
        BuildToolMode.None or BuildToolMode.Place or _ => "build.palette.order.demolish",
    };

    private static string DirectionKey(StructureRotation rot) => rot switch
    {
        StructureRotation.North => "build.palette.dir.north",
        StructureRotation.East => "build.palette.dir.east",
        StructureRotation.South => "build.palette.dir.south",
        StructureRotation.West => "build.palette.dir.west",
        _ => "build.palette.dir.north",
    };

    private static bool Contains(in RectangleF rect, Vector2 p) =>
        p.X >= rect.X && p.X <= rect.X + rect.Width && p.Y >= rect.Y && p.Y <= rect.Y + rect.Height;
}
