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
    private const float PanelWidth = 540f;
    private const float PanelHeight = 136f;
    private const float BottomOffsetFromViewport = 152f;
    private const float TabHeight = 24f;
    private const float ItemButtonSize = 46f;
    private const float ItemGap = 6f;
    private const float ControlBarHeight = 22f;
    private const int CategoryTabCount = 7;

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

    public bool TryHandleClick(Vector2 mousePos, IWorldReadModel world, BuildPaletteState state, int viewportWidth, int viewportHeight)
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
        RectangleF closeRect = new(panel.X + panel.Width - 26f, panel.Y + 4f, 20f, 20f);
        if (Contains(closeRect, mousePos))
        {
            state.Close();
            return true;
        }

        float tabsLeft = panel.X + 8f;
        float tabsY = panel.Y + 6f;
        float tabsAvailWidth = panel.Width - 40f;
        float tabWidth = MathF.Floor((tabsAvailWidth - ((CategoryTabCount - 1) * 4f)) / CategoryTabCount);
        for (int i = 0; i < CategoryTabCount; i++)
        {
            RectangleF tabRect = new(tabsLeft + (i * (tabWidth + 4f)), tabsY, tabWidth, TabHeight);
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
        float itemsY = panel.Y + 36f;
        if (state.OrdersTabSelected)
        {
            float orderWidth = MathF.Floor((panel.Width - 16f - ((s_orderTools.Length - 1) * 6f)) / s_orderTools.Length);
            for (int i = 0; i < s_orderTools.Length; i++)
            {
                RectangleF rect = new(panel.X + 8f + (i * (orderWidth + 6f)), itemsY + 6f, orderWidth, 34f);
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
            float x = panel.X + 8f;
            for (int i = 0; i < _categoryItems.Count; i++)
            {
                RectangleF slotRect = new(x + (i * (ItemButtonSize + ItemGap)), itemsY, ItemButtonSize, ItemButtonSize);
                if (slotRect.X + slotRect.Width > panel.X + panel.Width - 6f)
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
        float controlsY = panel.Y + panel.Height - ControlBarHeight - 8f;
        float drawBtnW = 58f;
        for (int i = 0; i < s_drawModes.Length; i++)
        {
            RectangleF modeRect = new(panel.X + 8f + (i * (drawBtnW + 4f)), controlsY, drawBtnW, ControlBarHeight);
            if (Contains(modeRect, mousePos))
            {
                state.DrawMode = s_drawModes[i];
                state.CancelDrag();
                return true;
            }
        }

        RectangleF rotateRect = new(panel.X + panel.Width - 118f, controlsY, 110f, ControlBarHeight);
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
        IWorldReadModel world,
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
        RectangleF closeRect = new(panel.X + panel.Width - 26f, panel.Y + 4f, 20f, 20f);
        skin.DrawButton(spriteBatch, in closeRect, CarbonUiPalette.DangerFill, CarbonUiPalette.DangerBorder);

        // Category tabs
        float tabsLeft = panel.X + 8f;
        float tabsY = panel.Y + 6f;
        float tabsAvailWidth = panel.Width - 40f;
        float tabWidth = MathF.Floor((tabsAvailWidth - ((CategoryTabCount - 1) * 4f)) / CategoryTabCount);
        for (int i = 0; i < CategoryTabCount; i++)
        {
            RectangleF tabRect = new(tabsLeft + (i * (tabWidth + 4f)), tabsY, tabWidth, TabHeight);
            bool active = i < s_categories.Length ? (!state.OrdersTabSelected && state.ActiveCategory == s_categories[i]) : state.OrdersTabSelected;
            bool hovered = mousePos is { } mp && Contains(tabRect, mp);
            ColorRgba fill = active ? CarbonUiPalette.SlotSelectedFill : (hovered ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill);
            ColorRgba border = active ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle;
            skin.DrawButton(spriteBatch, in tabRect, fill, border);
        }

        // Row 2: Structure items or Order buttons
        float itemsY = panel.Y + 36f;
        if (state.OrdersTabSelected)
        {
            float orderWidth = MathF.Floor((panel.Width - 16f - ((s_orderTools.Length - 1) * 6f)) / s_orderTools.Length);
            for (int i = 0; i < s_orderTools.Length; i++)
            {
                RectangleF rect = new(panel.X + 8f + (i * (orderWidth + 6f)), itemsY + 6f, orderWidth, 34f);
                bool active = state.ToolMode == s_orderTools[i];
                ColorRgba fill = active ? CarbonUiPalette.SlotSelectedFill : CarbonUiPalette.SlotFill;
                ColorRgba border = active ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle;
                skin.DrawButton(spriteBatch, in rect, fill, border);
            }
        }
        else if (world.StructureDefinitions is { } catalog)
        {
            CollectCategoryDefinitions(catalog, state.ActiveCategory, _categoryItems);
            float x = panel.X + 8f;
            for (int i = 0; i < _categoryItems.Count; i++)
            {
                RectangleF slotRect = new(x + (i * (ItemButtonSize + ItemGap)), itemsY, ItemButtonSize, ItemButtonSize);
                if (slotRect.X + slotRect.Width > panel.X + panel.Width - 6f)
                {
                    break;
                }

                StructureDefinition def = _categoryItems[i];
                bool selected = state.ToolMode == BuildToolMode.Place && state.SelectedStructure == def.Type;
                bool hasKit = HasStructureKit(world, def.Type);
                ColorRgba fill = selected ? CarbonUiPalette.SlotSelectedFill : CarbonUiPalette.SlotFill;
                ColorRgba border = selected
                    ? CarbonUiPalette.BorderActive
                    : (hasKit ? CarbonUiPalette.BorderSubtle : CarbonUiPalette.DangerBorder);
                skin.DrawSlot(spriteBatch, in slotRect, fill, border);
            }
        }

        // Row 3: Draw mode buttons + Rotate button
        float controlsY = panel.Y + panel.Height - ControlBarHeight - 8f;
        float drawBtnW = 58f;
        for (int i = 0; i < s_drawModes.Length; i++)
        {
            RectangleF modeRect = new(panel.X + 8f + (i * (drawBtnW + 4f)), controlsY, drawBtnW, ControlBarHeight);
            bool active = state.DrawMode == s_drawModes[i];
            skin.DrawButton(
                spriteBatch,
                in modeRect,
                active ? CarbonUiPalette.SlotSelectedFill : CarbonUiPalette.SlotFill,
                active ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);
        }

        RectangleF rotateRect = new(panel.X + panel.Width - 118f, controlsY, 110f, ControlBarHeight);
        skin.DrawButton(spriteBatch, in rotateRect, CarbonUiPalette.SlotFill, CarbonUiPalette.BorderSubtle);
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtRepository? art,
        BuildPaletteState state,
        int viewportWidth,
        int viewportHeight)
    {
        if (!state.IsOpen || state.OrdersTabSelected || world.StructureDefinitions is not { } catalog || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        RectangleF panel = ComputePanelBounds(viewportWidth, viewportHeight);
        float itemsY = panel.Y + 36f;
        float x = panel.X + 8f;
        CollectCategoryDefinitions(catalog, state.ActiveCategory, _categoryItems);
        BonePose pose = BonePose.Identity;

        for (int i = 0; i < _categoryItems.Count; i++)
        {
            RectangleF slotRect = new(x + (i * (ItemButtonSize + ItemGap)), itemsY, ItemButtonSize, ItemButtonSize);
            if (slotRect.X + slotRect.Width > panel.X + panel.Width - 6f)
            {
                break;
            }

            StructureDefinition def = _categoryItems[i];
            bool hasKit = HasStructureKit(world, def.Type);
            byte alpha = hasKit ? (byte)255 : (byte)110;
            if (art is not null && art.TryGetStructure((byte)def.Type, out CompiledStructureArt? structArt) && structArt.Shapes.Length > 0)
            {
                Vector2 origin = new(slotRect.X + ((slotRect.Width - 32f) * 0.5f), slotRect.Y + ((slotRect.Height - 32f) * 0.5f));
                CompiledVectorShape[] shapes = structArt.Shapes;
                for (int s = 0; s < shapes.Length; s++)
                {
                    VectorRigRenderer.DrawShapeAt(batch, in shapes[s], in pose, origin, 1f, 1f, hitFlash: 0f, alpha: alpha);
                }
            }
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        BuildPaletteState state,
        int viewportWidth,
        int viewportHeight)
    {
        if (!state.IsOpen || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        RectangleF panel = ComputePanelBounds(viewportWidth, viewportHeight);

        RectangleF closeRect = new(panel.X + panel.Width - 26f, panel.Y + 4f, 20f, 20f);
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, "X", in closeRect, CarbonUiPalette.TextPrimary, CarbonUiPalette.TextOutline, 0.85f);

        float tabsLeft = panel.X + 8f;
        float tabsY = panel.Y + 6f;
        float tabsAvailWidth = panel.Width - 40f;
        float tabWidth = MathF.Floor((tabsAvailWidth - ((CategoryTabCount - 1) * 4f)) / CategoryTabCount);
        for (int i = 0; i < CategoryTabCount; i++)
        {
            RectangleF tabRect = new(tabsLeft + (i * (tabWidth + 4f)), tabsY, tabWidth, TabHeight);
            string label = i < s_categories.Length ? GameText.Get(CategoryKey(s_categories[i])) : GameText.Get("build.palette.cat.orders");
            bool active = i < s_categories.Length ? (!state.OrdersTabSelected && state.ActiveCategory == s_categories[i]) : state.OrdersTabSelected;
            ColorRgba color = active ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextPrimary;
            string fitted = CarbonUiSkin.TruncateToWidth(font, label, tabRect.Width - 6f, 0.78f);
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, fitted, in tabRect, color, CarbonUiPalette.TextOutline, 0.78f);
        }

        float itemsY = panel.Y + 36f;
        if (state.OrdersTabSelected)
        {
            float orderWidth = MathF.Floor((panel.Width - 16f - ((s_orderTools.Length - 1) * 6f)) / s_orderTools.Length);
            for (int i = 0; i < s_orderTools.Length; i++)
            {
                RectangleF rect = new(panel.X + 8f + (i * (orderWidth + 6f)), itemsY + 6f, orderWidth, 34f);
                string label = CarbonUiSkin.TruncateToWidth(font, GameText.Get(OrderKey(s_orderTools[i])), rect.Width - 8f, 0.82f);
                ColorRgba color = state.ToolMode == s_orderTools[i] ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextPrimary;
                CarbonUiSkin.DrawCenteredText(spriteBatch, font, label, in rect, color, CarbonUiPalette.TextOutline, 0.82f);
            }
        }
        else if (world.StructureDefinitions is { } catalog)
        {
            CollectCategoryDefinitions(catalog, state.ActiveCategory, _categoryItems);
            float x = panel.X + 8f;
            for (int i = 0; i < _categoryItems.Count; i++)
            {
                RectangleF slotRect = new(x + (i * (ItemButtonSize + ItemGap)), itemsY, ItemButtonSize, ItemButtonSize);
                if (slotRect.X + slotRect.Width > panel.X + panel.Width - 6f)
                {
                    break;
                }

                StructureDefinition def = _categoryItems[i];
                if (!HasStructureKit(world, def.Type))
                {
                    string noKit = CarbonUiSkin.TruncateToWidth(font, GameText.Get("build.palette.no_kit"), slotRect.Width - 4f, 0.65f);
                    CarbonUiSkin.DrawCenteredText(spriteBatch, font, noKit, new RectangleF(slotRect.X, slotRect.Y + slotRect.Height - 14f, slotRect.Width, 12f), CarbonUiPalette.DangerBorder, CarbonUiPalette.TextOutline, 0.65f);
                }
            }
        }

        float controlsY = panel.Y + panel.Height - ControlBarHeight - 8f;
        float drawBtnW = 58f;
        for (int i = 0; i < s_drawModes.Length; i++)
        {
            RectangleF modeRect = new(panel.X + 8f + (i * (drawBtnW + 4f)), controlsY, drawBtnW, ControlBarHeight);
            string label = CarbonUiSkin.TruncateToWidth(font, GameText.Get(DrawModeKey(s_drawModes[i])), modeRect.Width - 6f, 0.74f);
            ColorRgba color = state.DrawMode == s_drawModes[i] ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextPrimary;
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, label, in modeRect, color, CarbonUiPalette.TextOutline, 0.74f);
        }

        RectangleF rotateRect = new(panel.X + panel.Width - 118f, controlsY, 110f, ControlBarHeight);
        string dir = GameText.Get(DirectionKey(state.Rotation));
        string rotLabel = CarbonUiSkin.TruncateToWidth(font, GameText.Format("build.palette.rotate", new TextArg("dir", dir)), rotateRect.Width - 6f, 0.74f);
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, rotLabel, in rotateRect, CarbonUiPalette.TextPrimary, CarbonUiPalette.TextOutline, 0.74f);
    }

    internal static RectangleF ComputePanelBounds(int viewportWidth, int viewportHeight)
    {
        float x = MathF.Floor((viewportWidth - PanelWidth) * 0.5f);
        float y = MathF.Max(8f, viewportHeight - BottomOffsetFromViewport - PanelHeight);
        return new RectangleF(x, y, PanelWidth, PanelHeight);
    }

    internal static bool HasStructureKit(IWorldReadModel world, StructureType structureType)
    {
        uint kitId = world.Items.Rules.ResolveStructureKitItemId((byte)structureType);
        if (kitId == 0U)
        {
            return false;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].ItemId == kitId && slots[i].Quantity > 0)
            {
                return true;
            }
        }

        return false;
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
