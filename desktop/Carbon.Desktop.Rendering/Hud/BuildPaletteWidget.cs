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
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.Hud;

/// <summary>
/// RimWorld-style Architect Build Palette docked above the hotbar (<c>[B]</c>, ADR-046): category tabs with mini
/// vector glyphs, labeled blueprint cards with material/tool readiness pips, a live material inspector strip, draw
/// shapes (<c>1x1</c>, <c>Line</c>, <c>Box</c>, <c>Fill</c>), rotation (<c>[R]</c>), and Orders tools.
/// </summary>
internal sealed class BuildPaletteWidget
{
    private const float ItemIconScale = 1.15f;

    private static readonly ColorRgba s_inspectorFill = new(8, 12, 20, 185);
    private static readonly ColorRgba s_readyDot = new(74, 222, 128, 255);
    private static readonly ColorRgba s_missingMatDot = new(251, 191, 36, 255);
    private static readonly ColorRgba s_shortText = new(252, 165, 165, 255);
    private static readonly ColorRgba s_readyText = new(134, 239, 172, 255);
    private static readonly ColorRgba s_demolishAccent = new(239, 68, 68, 255);
    private static readonly ColorRgba s_repairAccent = new(74, 222, 128, 255);
    private static readonly ColorRgba s_uninstallAccent = new(234, 179, 8, 255);
    private static readonly ColorRgba s_noRoofAccent = new(96, 165, 250, 255);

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
    private readonly CachedText[] _costLabels = [new(), new(), new(), new()];
    private readonly CachedText _needHammerText = new();
    private readonly CachedText _rotateText = new();

    private StructureType _hoveredStructure;
    private BuildToolMode _hoveredOrderTool;

    /// <summary>Gets the distance from the bottom of the canvas to the top edge of the docked palette.</summary>
    internal static float DockedTopFromBottom => BuildPaletteLayout.DockedTopFromBottom;

    internal static RectangleF ComputePanelBounds(int viewportWidth, int viewportHeight) =>
        BuildPaletteLayout.ComputePanelBounds(viewportWidth, viewportHeight);

    public bool ContainsPoint(Vector2 mousePos, BuildPaletteState state, int viewportWidth, int viewportHeight)
    {
        if (!state.IsOpen || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        RectangleF bounds = BuildPaletteLayout.ComputePanelBounds(viewportWidth, viewportHeight);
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

        RectangleF panel = BuildPaletteLayout.ComputePanelBounds(viewportWidth, viewportHeight);
        if (!Contains(panel, mousePos))
        {
            return false;
        }

        if (Contains(BuildPaletteLayout.GetCloseRect(in panel), mousePos))
        {
            state.Close();
            return true;
        }

        for (int i = 0; i < BuildPaletteLayout.CategoryTabCount; i++)
        {
            if (Contains(BuildPaletteLayout.GetTabRect(in panel, i), mousePos))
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

        if (state.IsOrdersTabSelected)
        {
            for (int i = 0; i < s_orderTools.Length; i++)
            {
                if (Contains(BuildPaletteLayout.GetOrderRect(in panel, i, s_orderTools.Length), mousePos))
                {
                    state.SelectOrderTool(s_orderTools[i]);
                    return true;
                }
            }
        }
        else if (world.StructureDefinitions is { } catalog)
        {
            CollectCategoryDefinitions(catalog, state.ActiveCategory, _categoryItems);
            for (int i = 0; i < _categoryItems.Count; i++)
            {
                RectangleF card = BuildPaletteLayout.GetCardRect(in panel, i);
                if (!BuildPaletteLayout.FitsInPanel(in panel, in card))
                {
                    break;
                }

                if (Contains(card, mousePos))
                {
                    state.SelectStructure(_categoryItems[i].Type, _categoryItems[i].Category);
                    return true;
                }
            }
        }

        for (int i = 0; i < s_drawModes.Length; i++)
        {
            if (Contains(BuildPaletteLayout.GetDrawModeRect(in panel, i), mousePos))
            {
                state.DrawMode = s_drawModes[i];
                state.CancelDrag();
                return true;
            }
        }

        if (Contains(BuildPaletteLayout.GetRotateRect(in panel), mousePos))
        {
            state.RotateClockwise();
            return true;
        }

        return true;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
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

        _hoveredStructure = StructureType.None;
        _hoveredOrderTool = BuildToolMode.None;

        RectangleF panel = BuildPaletteLayout.ComputePanelBounds(viewportWidth, viewportHeight);
        skin.DrawCard(spriteBatch, in panel, UiPalette.BorderOuter, bodyAlpha: 244);

        RectangleF closeRect = BuildPaletteLayout.GetCloseRect(in panel);
        bool closeHover = mousePos is { } cmp && Contains(closeRect, cmp);
        skin.DrawButton(
            spriteBatch,
            in closeRect,
            closeHover ? UiPalette.DangerFill : UiPalette.SlotFill,
            closeHover ? UiPalette.DangerBorder : UiPalette.BorderSubtle);

        for (int i = 0; i < BuildPaletteLayout.CategoryTabCount; i++)
        {
            RectangleF tabRect = BuildPaletteLayout.GetTabRect(in panel, i);
            bool active = i < s_categories.Length ? (!state.IsOrdersTabSelected && state.ActiveCategory == s_categories[i]) : state.IsOrdersTabSelected;
            bool hovered = mousePos is { } mp && Contains(tabRect, mp);
            ColorRgba fill = active ? UiPalette.SlotSelectedFill : (hovered ? UiPalette.SlotHoverFill : UiPalette.SlotFill);
            ColorRgba border = active ? UiPalette.BorderActive : UiPalette.BorderSubtle;
            skin.DrawButton(spriteBatch, in tabRect, fill, border);
        }

        if (state.IsOrdersTabSelected)
        {
            for (int i = 0; i < s_orderTools.Length; i++)
            {
                RectangleF rect = BuildPaletteLayout.GetOrderRect(in panel, i, s_orderTools.Length);
                bool active = state.ToolMode == s_orderTools[i];
                bool hovered = mousePos is { } mp && Contains(rect, mp);
                if (hovered)
                {
                    _hoveredOrderTool = s_orderTools[i];
                }

                ColorRgba fill = active ? UiPalette.SlotSelectedFill : (hovered ? UiPalette.SlotHoverFill : UiPalette.SlotFill);
                ColorRgba border = active ? UiPalette.BorderActive : UiPalette.BorderSubtle;
                skin.DrawButton(spriteBatch, in rect, fill, border);
            }
        }
        else if (construction.StructureDefinitions is { } catalog)
        {
            Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            inventory.CopyInventorySlots(slots);
            CollectCategoryDefinitions(catalog, state.ActiveCategory, _categoryItems);

            for (int i = 0; i < _categoryItems.Count; i++)
            {
                RectangleF card = BuildPaletteLayout.GetCardRect(in panel, i);
                if (!BuildPaletteLayout.FitsInPanel(in panel, in card))
                {
                    break;
                }

                StructureDefinition def = _categoryItems[i];
                bool selected = state.ToolMode == BuildToolMode.Place && state.SelectedStructure == def.Type;
                bool hovered = mousePos is { } mp && Contains(card, mp);
                if (hovered)
                {
                    _hoveredStructure = def.Type;
                }

                bool hasHammer = inventory.Items.Rules.HasBuildToolForTier(slots, def.ToolTier);
                ColorRgba fill = selected ? UiPalette.SlotSelectedFill : (hovered ? UiPalette.SlotHoverFill : UiPalette.SlotFill);
                ColorRgba border = selected
                    ? UiPalette.BorderActive
                    : (hasHammer ? UiPalette.BorderSubtle : UiPalette.DangerBorder);
                skin.DrawSlot(spriteBatch, in card, fill, border);
            }
        }

        skin.DrawInset(spriteBatch, BuildPaletteLayout.GetInspectorRect(in panel), s_inspectorFill, UiPalette.BorderSubtle);

        for (int i = 0; i < s_drawModes.Length; i++)
        {
            RectangleF modeRect = BuildPaletteLayout.GetDrawModeRect(in panel, i);
            bool active = state.DrawMode == s_drawModes[i];
            bool hovered = mousePos is { } mp && Contains(modeRect, mp);
            skin.DrawButton(
                spriteBatch,
                in modeRect,
                active ? UiPalette.SlotSelectedFill : (hovered ? UiPalette.SlotHoverFill : UiPalette.SlotFill),
                active ? UiPalette.BorderActive : UiPalette.BorderSubtle);
        }

        RectangleF rotateRect = BuildPaletteLayout.GetRotateRect(in panel);
        bool rotateHovered = mousePos is { } rmp && Contains(rotateRect, rmp);
        skin.DrawButton(spriteBatch, in rotateRect, rotateHovered ? UiPalette.SlotHoverFill : UiPalette.SlotFill, UiPalette.BorderSubtle);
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
        if (!state.IsOpen || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        RectangleF panel = BuildPaletteLayout.ComputePanelBounds(viewportWidth, viewportHeight);
        UiGlyphs.DrawClose(batch, BuildPaletteLayout.GetCloseRect(in panel), UiPalette.TextPrimary);

        for (int i = 0; i < BuildPaletteLayout.CategoryTabCount; i++)
        {
            RectangleF tabRect = BuildPaletteLayout.GetTabRect(in panel, i);
            bool active = i < s_categories.Length ? (!state.IsOrdersTabSelected && state.ActiveCategory == s_categories[i]) : state.IsOrdersTabSelected;
            if (active)
            {
                batch.FillRectangle(new RectangleF(tabRect.X + 2f, tabRect.Bottom - 2f, MathF.Max(0f, tabRect.Width - 4f), 2f), UiPalette.BorderActive);
            }

            DrawCategoryIcon(batch, i, new Vector2(tabRect.X + 12f, tabRect.Y + (tabRect.Height * 0.5f)), active ? UiPalette.TextWarm : UiPalette.TextMuted);
        }

        if (state.IsOrdersTabSelected)
        {
            for (int i = 0; i < s_orderTools.Length; i++)
            {
                RectangleF rect = BuildPaletteLayout.GetOrderRect(in panel, i, s_orderTools.Length);
                ColorRgba accent = OrderAccent(s_orderTools[i]);
                batch.FillRectangle(new RectangleF(rect.X + 4f, rect.Y + 3f, rect.Width - 8f, 2f), accent);
                DrawOrderIcon(batch, s_orderTools[i], new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + 21f), accent);
            }
        }
        else if (construction.StructureDefinitions is { } catalog)
        {
            Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            inventory.CopyInventorySlots(slots);
            CollectCategoryDefinitions(catalog, state.ActiveCategory, _categoryItems);
            float iconSize = 32f * ItemIconScale;
            BonePose pose = BonePose.Identity;

            for (int i = 0; i < _categoryItems.Count; i++)
            {
                RectangleF card = BuildPaletteLayout.GetCardRect(in panel, i);
                if (!BuildPaletteLayout.FitsInPanel(in panel, in card))
                {
                    break;
                }

                StructureDefinition def = _categoryItems[i];
                bool selected = state.ToolMode == BuildToolMode.Place && state.SelectedStructure == def.Type;
                if (selected)
                {
                    batch.FillRectangle(new RectangleF(card.X + 3f, card.Y + 3f, 4f, 4f), UiPalette.BorderActive);
                }

                bool hasHammer = inventory.Items.Rules.HasBuildToolForTier(slots, def.ToolTier);
                bool hasMats = HasAllMaterials(inventory, slots, def.Cost);
                byte alpha = hasHammer ? (byte)255 : (byte)110;
                if (art is not null && art.TryGetStructure((byte)def.Type, out CompiledStructureArt? structArt) && structArt.Shapes.Length > 0)
                {
                    Vector2 origin = new(card.X + ((card.Width - iconSize) * 0.5f), card.Y + 6f + ((48f - iconSize) * 0.5f));
                    CompiledVectorShape[] shapes = structArt.Shapes;
                    for (int s = 0; s < shapes.Length; s++)
                    {
                        VectorRigRenderer.DrawShapeAt(batch, in shapes[s], in pose, origin, ItemIconScale, ItemIconScale, hitFlash: 0f, alpha: alpha);
                    }
                }

                ColorRgba dotColor = !hasHammer ? s_demolishAccent : (hasMats ? s_readyDot : s_missingMatDot);
                batch.FillCircle(new Vector2(card.Right - 7f, card.Y + 7f), 2.5f, dotColor, 10);
            }
        }

        for (int i = 0; i < s_drawModes.Length; i++)
        {
            RectangleF modeRect = BuildPaletteLayout.GetDrawModeRect(in panel, i);
            bool active = state.DrawMode == s_drawModes[i];
            DrawModeGlyph(batch, s_drawModes[i], new Vector2(modeRect.X + 13f, modeRect.Y + (modeRect.Height * 0.5f)), active ? UiPalette.TextWarm : UiPalette.TextMuted);
        }

        RectangleF rotateRect = BuildPaletteLayout.GetRotateRect(in panel);
        DrawDirectionArrow(batch, state.Rotation, new Vector2(rotateRect.X + 14f, rotateRect.Y + (rotateRect.Height * 0.5f)), UiPalette.TextWarm);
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

        RectangleF panel = BuildPaletteLayout.ComputePanelBounds(viewportWidth, viewportHeight);
        ColorRgba outline = UiPalette.TextOutline;

        for (int i = 0; i < BuildPaletteLayout.CategoryTabCount; i++)
        {
            RectangleF tabRect = BuildPaletteLayout.GetTabRect(in panel, i);
            RectangleF textRect = new(tabRect.X + 18f, tabRect.Y, MathF.Max(0f, tabRect.Width - 20f), tabRect.Height);
            string label = i < s_categories.Length ? GameText.Get(CategoryKey(s_categories[i])) : GameText.Get("build.palette.cat.orders");
            bool active = i < s_categories.Length ? (!state.IsOrdersTabSelected && state.ActiveCategory == s_categories[i]) : state.IsOrdersTabSelected;
            ColorRgba color = active ? UiPalette.TextWarm : UiPalette.TextPrimary;
            string fitted = NineSliceUiSkin.TruncateToWidth(font, label, textRect.Width - 2f, 0.85f);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, fitted, in textRect, color, outline, 0.85f);
        }

        if (state.IsOrdersTabSelected)
        {
            for (int i = 0; i < s_orderTools.Length; i++)
            {
                RectangleF rect = BuildPaletteLayout.GetOrderRect(in panel, i, s_orderTools.Length);
                RectangleF labelRect = new(rect.X + 4f, rect.Y + 34f, rect.Width - 8f, 20f);
                string label = NineSliceUiSkin.TruncateToWidth(font, GameText.Get(OrderKey(s_orderTools[i])), labelRect.Width, 0.90f);
                ColorRgba color = state.ToolMode == s_orderTools[i] ? UiPalette.TextWarm : UiPalette.TextPrimary;
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, label, in labelRect, color, outline, 0.90f);
            }
        }
        else if (construction.StructureDefinitions is { } catalog)
        {
            Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            inventory.CopyInventorySlots(slots);
            CollectCategoryDefinitions(catalog, state.ActiveCategory, _categoryItems);

            for (int i = 0; i < _categoryItems.Count; i++)
            {
                RectangleF card = BuildPaletteLayout.GetCardRect(in panel, i);
                if (!BuildPaletteLayout.FitsInPanel(in panel, in card))
                {
                    break;
                }

                StructureDefinition def = _categoryItems[i];
                bool selected = state.ToolMode == BuildToolMode.Place && state.SelectedStructure == def.Type;
                RectangleF nameRect = new(card.X + 3f, card.Bottom - 23f, card.Width - 6f, 20f);
                string fittedName = NineSliceUiSkin.TruncateToWidth(font, GameText.StructureName(def.Type), nameRect.Width, 0.76f);
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, fittedName, in nameRect, selected ? UiPalette.TextWarm : UiPalette.TextPrimary, outline, 0.76f);

                if (!inventory.Items.Rules.HasBuildToolForTier(slots, def.ToolTier))
                {
                    byte requiredTier = ItemRules.RequiredBuildToolTier(def.ToolTier);
                    string needHammer = NineSliceUiSkin.TruncateToWidth(font, _needHammerText.Format("build.palette.need_hammer", new TextArg("tier", requiredTier)), card.Width - 8f, 0.70f);
                    NineSliceUiSkin.DrawCenteredText(spriteBatch, font, needHammer, new RectangleF(card.X + 4f, card.Y + 4f, card.Width - 14f, 14f), s_shortText, outline, 0.70f);
                }
            }
        }

        this.DrawInspectorText(spriteBatch, font, construction, inventory, state, in panel, outline);

        for (int i = 0; i < s_drawModes.Length; i++)
        {
            RectangleF modeRect = BuildPaletteLayout.GetDrawModeRect(in panel, i);
            RectangleF labelRect = new(modeRect.X + 20f, modeRect.Y, MathF.Max(0f, modeRect.Width - 22f), modeRect.Height);
            string label = NineSliceUiSkin.TruncateToWidth(font, GameText.Get(DrawModeKey(s_drawModes[i])), labelRect.Width - 4f, 0.82f);
            ColorRgba color = state.DrawMode == s_drawModes[i] ? UiPalette.TextWarm : UiPalette.TextPrimary;
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, label, in labelRect, color, outline, 0.82f);
        }

        RectangleF rotateRect = BuildPaletteLayout.GetRotateRect(in panel);
        RectangleF rotLabelRect = new(rotateRect.X + 22f, rotateRect.Y, MathF.Max(0f, rotateRect.Width - 26f), rotateRect.Height);
        string dir = GameText.Get(DirectionKey(state.Rotation));
        string rotLabel = NineSliceUiSkin.TruncateToWidth(font, _rotateText.Format("build.palette.rotate", new TextArg("dir", dir)), rotLabelRect.Width - 4f, 0.82f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, rotLabel, in rotLabelRect, UiPalette.TextPrimary, outline, 0.82f);
    }

    internal static bool HasRequiredHammer(IWorldInventoryView world, byte structureToolTier)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        return world.Items.Rules.HasBuildToolForTier(slots, structureToolTier);
    }

    internal static bool HasAllMaterials(IWorldInventoryView inventory, ReadOnlySpan<ItemSlot> bagSlots, IReadOnlyList<MaterialCost> costs)
    {
        for (int i = 0; i < costs.Count; i++)
        {
            if (CountItem(inventory, bagSlots, costs[i].ItemId) < costs[i].Quantity)
            {
                return false;
            }
        }

        return true;
    }

    private void DrawInspectorText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldConstructionView construction,
        IWorldInventoryView inventory,
        BuildPaletteState state,
        in RectangleF panel,
        ColorRgba outline)
    {
        RectangleF strip = BuildPaletteLayout.GetInspectorRect(in panel);
        float textY = strip.Y + MathF.Floor((strip.Height - (font.LineHeight * 0.84f)) * 0.5f);

        if (state.IsOrdersTabSelected)
        {
            BuildToolMode tool = _hoveredOrderTool != BuildToolMode.None ? _hoveredOrderTool : state.ToolMode;
            string orderText = tool is BuildToolMode.Demolish or BuildToolMode.Repair or BuildToolMode.Uninstall or BuildToolMode.NoRoof
                ? GameText.Get(OrderKey(tool))
                : GameText.Get("build.palette.select_hint");
            spriteBatch.DrawOutlinedString(font, NineSliceUiSkin.TruncateToWidth(font, orderText, strip.Width - 16f, 0.84f), new Vector2(strip.X + 8f, textY), UiPalette.TextPrimary, outline, 1, 0.84f);
            return;
        }

        StructureType inspectedType = _hoveredStructure != StructureType.None
            ? _hoveredStructure
            : (state.ToolMode == BuildToolMode.Place ? state.SelectedStructure : StructureType.None);
        if (inspectedType == StructureType.None ||
            construction.StructureDefinitions is not { } catalog ||
            !catalog.TryGet(inspectedType, out StructureDefinition def))
        {
            spriteBatch.DrawOutlinedString(font, NineSliceUiSkin.TruncateToWidth(font, GameText.Get("build.palette.select_hint"), strip.Width - 16f, 0.84f), new Vector2(strip.X + 8f, textY), UiPalette.TextMuted, outline, 1, 0.84f);
            return;
        }

        string title = GameText.StructureName(def.Type);
        spriteBatch.DrawOutlinedString(font, title, new Vector2(strip.X + 8f, textY), UiPalette.TextWarm, outline, 1, 0.84f);

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        float rightEdge = strip.Right - 8f;
        float minLeft = strip.X + 14f + font.MeasureString(title, TextLayoutOptions.Default, 0.84f).Width;

        for (int c = Math.Min(def.Cost.Count, _costLabels.Length) - 1; c >= 0; c--)
        {
            MaterialCost cost = def.Cost[c];
            int have = CountItem(inventory, slots, cost.ItemId);
            string itemName = ResolveItemDisplayName(inventory, cost.ItemId);
            string formatted = _costLabels[c].Format(
                "build.palette.material_cost",
                new TextArg("item", itemName),
                new TextArg("have", have),
                new TextArg("need", cost.Quantity));
            float w = font.MeasureString(formatted, TextLayoutOptions.Default, 0.82f).Width;
            if (rightEdge - w < minLeft)
            {
                break;
            }

            rightEdge -= w;
            ColorRgba costColor = have >= cost.Quantity ? s_readyText : s_shortText;
            spriteBatch.DrawOutlinedString(font, formatted, new Vector2(rightEdge, textY), costColor, outline, 1, 0.82f);
            rightEdge -= 12f;
        }
    }

    private static int CountItem(IWorldInventoryView inventory, ReadOnlySpan<ItemSlot> slots, string itemCode)
    {
        if (!inventory.Items.Rules.ItemCatalog.TryGetByCode(itemCode, out ItemCatalogEntry? entry))
        {
            return 0;
        }

        return PlayerInventoryLayout.CountItem(slots, entry.Id);
    }

    private static string ResolveItemDisplayName(IWorldInventoryView inventory, string itemCode)
    {
        string fallback = inventory.Items.Rules.ItemCatalog.TryGetByCode(itemCode, out ItemCatalogEntry? entry) ? entry.Name : itemCode;
        return GameText.ItemName(itemCode, fallback);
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

    private static void DrawCategoryIcon(GeometryBatch batch, int index, Vector2 c, ColorRgba color)
    {
        switch (index)
        {
            case 0: // Wall
                batch.DrawRectangle(new RectangleF(c.X - 5f, c.Y - 4f, 10f, 8f), color, 1.3f);
                batch.DrawLine(new Vector2(c.X - 5f, c.Y), new Vector2(c.X + 5f, c.Y), color, 1.1f);
                batch.DrawLine(new Vector2(c.X, c.Y - 4f), new Vector2(c.X, c.Y), color, 1.1f);
                break;
            case 1: // Door
                batch.DrawRectangle(new RectangleF(c.X - 4f, c.Y - 5f, 8f, 10f), color, 1.3f);
                batch.FillCircle(new Vector2(c.X + 1.5f, c.Y), 1.2f, color, 8);
                break;
            case 2: // Floor
                batch.DrawRectangle(new RectangleF(c.X - 5f, c.Y - 5f, 10f, 10f), color, 1.2f);
                batch.DrawLine(new Vector2(c.X, c.Y - 5f), new Vector2(c.X, c.Y + 5f), color, 1f);
                batch.DrawLine(new Vector2(c.X - 5f, c.Y), new Vector2(c.X + 5f, c.Y), color, 1f);
                break;
            case 3: // Pillar
                batch.FillRectangle(new RectangleF(c.X - 4f, c.Y - 5f, 8f, 2f), color);
                batch.FillRectangle(new RectangleF(c.X - 2f, c.Y - 3f, 4f, 6f), color);
                batch.FillRectangle(new RectangleF(c.X - 4f, c.Y + 3f, 8f, 2f), color);
                break;
            case 4: // Station
                batch.FillRectangle(new RectangleF(c.X - 5f, c.Y - 3f, 10f, 3f), color);
                batch.FillRectangle(new RectangleF(c.X - 3f, c.Y, 6f, 4f), color);
                break;
            case 5: // Furniture
                batch.DrawRectangle(new RectangleF(c.X - 5f, c.Y - 3f, 10f, 7f), color, 1.3f);
                batch.DrawLine(new Vector2(c.X - 5f, c.Y), new Vector2(c.X + 5f, c.Y), color, 1.1f);
                break;
            default: // Orders
                batch.DrawLine(new Vector2(c.X - 4f, c.Y - 4f), new Vector2(c.X + 4f, c.Y + 4f), color, 1.6f);
                batch.DrawLine(new Vector2(c.X + 4f, c.Y - 4f), new Vector2(c.X - 4f, c.Y + 4f), color, 1.6f);
                break;
        }
    }

    private static void DrawOrderIcon(GeometryBatch batch, BuildToolMode mode, Vector2 c, ColorRgba color)
    {
        switch (mode)
        {
            case BuildToolMode.Demolish:
                batch.DrawLine(new Vector2(c.X - 7f, c.Y - 7f), new Vector2(c.X + 7f, c.Y + 7f), color, 2.2f);
                batch.DrawLine(new Vector2(c.X + 7f, c.Y - 7f), new Vector2(c.X - 7f, c.Y + 7f), color, 2.2f);
                break;
            case BuildToolMode.Repair:
                batch.FillRectangle(new RectangleF(c.X - 2f, c.Y - 7f, 4f, 14f), color);
                batch.FillRectangle(new RectangleF(c.X - 7f, c.Y - 2f, 14f, 4f), color);
                break;
            case BuildToolMode.Uninstall:
                batch.DrawRectangle(new RectangleF(c.X - 7f, c.Y - 2f, 14f, 9f), color, 1.6f);
                batch.FillTriangle(new Vector2(c.X, c.Y - 9f), new Vector2(c.X - 5f, c.Y - 4f), new Vector2(c.X + 5f, c.Y - 4f), color);
                break;
            case BuildToolMode.NoRoof:
            case BuildToolMode.None:
            case BuildToolMode.Place:
            default:
                batch.DrawLine(new Vector2(c.X - 8f, c.Y + 2f), new Vector2(c.X, c.Y - 6f), color, 1.8f);
                batch.DrawLine(new Vector2(c.X, c.Y - 6f), new Vector2(c.X + 8f, c.Y + 2f), color, 1.8f);
                batch.DrawLine(new Vector2(c.X - 6f, c.Y + 6f), new Vector2(c.X + 6f, c.Y - 6f), s_demolishAccent, 1.6f);
                break;
        }
    }

    private static void DrawModeGlyph(GeometryBatch batch, BuildDrawMode mode, Vector2 c, ColorRgba color)
    {
        switch (mode)
        {
            case BuildDrawMode.SingleTile:
                batch.FillRectangle(new RectangleF(c.X - 3f, c.Y - 3f, 6f, 6f), color);
                break;
            case BuildDrawMode.Line:
                batch.FillRectangle(new RectangleF(c.X - 5f, c.Y + 2f, 3f, 3f), color);
                batch.FillRectangle(new RectangleF(c.X - 1.5f, c.Y - 1.5f, 3f, 3f), color);
                batch.FillRectangle(new RectangleF(c.X + 2f, c.Y - 5f, 3f, 3f), color);
                break;
            case BuildDrawMode.EmptyRectangle:
                batch.DrawRectangle(new RectangleF(c.X - 5f, c.Y - 5f, 10f, 10f), color, 1.5f);
                break;
            case BuildDrawMode.FilledRectangle:
            default:
                batch.FillRectangle(new RectangleF(c.X - 5f, c.Y - 5f, 4f, 4f), color);
                batch.FillRectangle(new RectangleF(c.X + 1f, c.Y - 5f, 4f, 4f), color);
                batch.FillRectangle(new RectangleF(c.X - 5f, c.Y + 1f, 4f, 4f), color);
                batch.FillRectangle(new RectangleF(c.X + 1f, c.Y + 1f, 4f, 4f), color);
                break;
        }
    }

    private static void DrawDirectionArrow(GeometryBatch batch, StructureRotation rot, Vector2 c, ColorRgba color)
    {
        switch (rot)
        {
            case StructureRotation.North:
                batch.FillTriangle(new Vector2(c.X, c.Y - 5f), new Vector2(c.X - 4f, c.Y + 4f), new Vector2(c.X + 4f, c.Y + 4f), color);
                break;
            case StructureRotation.East:
                batch.FillTriangle(new Vector2(c.X + 5f, c.Y), new Vector2(c.X - 4f, c.Y - 4f), new Vector2(c.X - 4f, c.Y + 4f), color);
                break;
            case StructureRotation.South:
                batch.FillTriangle(new Vector2(c.X, c.Y + 5f), new Vector2(c.X - 4f, c.Y - 4f), new Vector2(c.X + 4f, c.Y - 4f), color);
                break;
            case StructureRotation.West:
            default:
                batch.FillTriangle(new Vector2(c.X - 5f, c.Y), new Vector2(c.X + 4f, c.Y - 4f), new Vector2(c.X + 4f, c.Y + 4f), color);
                break;
        }
    }

    private static ColorRgba OrderAccent(BuildToolMode mode) => mode switch
    {
        BuildToolMode.Demolish => s_demolishAccent,
        BuildToolMode.Repair => s_repairAccent,
        BuildToolMode.Uninstall => s_uninstallAccent,
        BuildToolMode.NoRoof or BuildToolMode.None or BuildToolMode.Place or _ => s_noRoofAccent,
    };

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
