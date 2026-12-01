// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Rendering.Hud.Inventory;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Desktop.Rendering.VectorArt.Animation;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Smelting;

namespace Carbon.Desktop.Rendering.Hud.Smelting;

/// <summary>
/// Draws the furnace window (ADR-053) from the server's last <see cref="FurnaceView"/>: the ore slot over a pixel flame
/// meter (the burned fuel not yet spent) over the fuel slot, a pixel arrow that fills while a smelt burns (advanced on
/// the client clock between pushes), the ingot slot, and the bag to load from. The window is purely visual: no status or
/// recipe text and no title, only item names (and the furnace name over the header icon) in a hover tooltip. Layout lives in <see cref="FurnaceLayout"/>; the server decides
/// everything.
/// </summary>
public static class FurnaceModalWidget
{
    // A 10 x 10 pixel flame (rows top to bottom): '.' empty, 'o' outer, 'm' middle, 'c' core, 'e' the ember bed.
    private static readonly string[] s_flame =
    [
        "....o.....",
        "....oo....",
        "...oomo.o.",
        "..oommo.oo",
        "..ommmoomo",
        ".oommcmmo.",
        ".omccccmo.",
        ".omccccmo.",
        "..ommmmo..",
        ".eeeeeeee.",
    ];

    private const int ArrowCols = 22;
    private const int ArrowRows = 7;
    private const int ArrowHeadCols = 4;

    private static readonly ColorRgba s_flameOuter = new(234, 88, 12, 255);
    private static readonly ColorRgba s_flameMiddle = new(251, 146, 60, 255);
    private static readonly ColorRgba s_flameCore = new(254, 240, 138, 255);
    private static readonly ColorRgba s_flameCold = new(58, 50, 46, 255);
    private static readonly ColorRgba s_ember = new(185, 28, 28, 255);
    private static readonly ColorRgba s_emberHot = new(249, 115, 22, 255);
    private static readonly ColorRgba s_ash = new(82, 76, 72, 255);
    private static readonly ColorRgba s_arrowFill = new(245, 158, 11, 255);
    private static readonly ColorRgba s_arrowEmpty = new(46, 52, 64, 255);
    private static readonly ColorRgba s_glow = new(249, 115, 22, 70);

    /// <summary>Draws the window in three passes (frames, art, text).</summary>
    /// <param name="spriteBatch">Sprite batch.</param>
    /// <param name="geometryBatch">Geometry batch.</param>
    /// <param name="skin">UI skin.</param>
    /// <param name="font">HUD font.</param>
    /// <param name="art">Vector art (item icons), when loaded.</param>
    /// <param name="screenProj">Screen projection.</param>
    /// <param name="inventory">The local bag and the synced item tables.</param>
    /// <param name="furnace">The open furnace.</param>
    /// <param name="dragSlot">The bag slot being dragged, or -1.</param>
    /// <param name="viewportWidth">Viewport width.</param>
    /// <param name="viewportHeight">Viewport height.</param>
    /// <param name="mouse">Cursor position, when known.</param>
    /// <param name="now">Client time (advances the smelt between pushes).</param>
    /// <param name="backdropFade">Open/close fade of the scrim.</param>
    public static void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        IVectorArtStore? art,
        Matrix4x4 screenProj,
        IWorldInventoryView inventory,
        FurnaceView furnace,
        int dragSlot,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        DateTimeOffset now,
        float backdropFade = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(furnace);
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
        (float ox, float oy) = FurnaceLayout.Origin(viewportWidth, viewportHeight);

        geometryBatch.Begin(screenProj);
        geometryBatch.FillRectangle(new RectangleF(0f, 0f, viewportWidth, viewportHeight), new ColorRgba(4, 6, 12, ModalTransition.ScaleAlpha(138, backdropFade)));
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawSkin(spriteBatch, skin, furnace, bag, dragSlot, ox, oy, mouse);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        DrawGeometry(geometryBatch, art, furnace, bag, dragSlot, ox, oy, mouse, now, FlameShare(furnace, inventory.Items.Rules.RecipeCatalog.Smelting, now));
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawTooltipCard(spriteBatch, skin, font, inventory, furnace, bag, dragSlot, ox, oy, mouse);
        DrawText(spriteBatch, font, inventory, furnace, bag, dragSlot, ox, oy, mouse);
        spriteBatch.End();
    }

    private static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, FurnaceView furnace, ReadOnlySpan<ItemSlot> bag, int dragSlot, float ox, float oy, Vector2? mouse)
    {
        skin.DrawWindow(spriteBatch, new RectangleF(ox, oy, FurnaceLayout.PanelW, FurnaceLayout.PanelH), furnace.IsLit ? UiPalette.BorderActive : UiPalette.BorderOuter, bodyAlpha: 246);
        skin.DrawCard(spriteBatch, FurnaceLayout.FurnaceCard(ox, oy), UiPalette.BorderSubtle, bodyAlpha: 236);
        skin.DrawCard(spriteBatch, FurnaceLayout.BagCard(ox, oy), UiPalette.BorderSubtle, bodyAlpha: 236);

        RectangleF close = FurnaceLayout.CloseRect(ox, oy);
        bool hoverClose = mouse.HasValue && close.Contains(mouse.Value);
        skin.DrawButton(spriteBatch, in close, hoverClose ? new ColorRgba(158, 46, 52, 245) : UiPalette.DangerFill, UiPalette.DangerBorder);

        DrawFurnaceSlot(spriteBatch, skin, FurnaceLayout.InputRect(ox, oy), mouse, dragSlot >= 0);
        DrawFurnaceSlot(spriteBatch, skin, FurnaceLayout.FuelRect(ox, oy), mouse, dragSlot >= 0);
        DrawFurnaceSlot(spriteBatch, skin, FurnaceLayout.OutputRect(ox, oy), mouse, highlightDrop: false);

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            RectangleF slot = FurnaceLayout.BagRect(ox, oy, i);
            bool hover = mouse.HasValue && slot.Contains(mouse.Value) && !bag[i].IsEmpty;
            skin.DrawSlot(
                spriteBatch,
                in slot,
                i == dragSlot ? UiPalette.SlotSelectedFill : hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill,
                i == dragSlot ? UiPalette.BorderActive : UiPalette.BorderSubtle);
        }
    }

    private static void DrawFurnaceSlot(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF rect, Vector2? mouse, bool highlightDrop)
    {
        bool hover = mouse.HasValue && rect.Contains(mouse.Value);
        skin.DrawSlot(
            spriteBatch,
            in rect,
            hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill,
            hover && highlightDrop ? UiPalette.ConfirmBorder : hover ? UiPalette.BorderActive : UiPalette.BorderOuter);
    }

    /// <summary>
    /// Gets the flame meter in [0, 1]: the burned fuel not yet spent, draining while a smelt burns by that recipe's fuel
    /// cost (a starfall ingot burns 4 units, a copper ingot 1), so higher-tier ore visibly eats more fuel.
    /// </summary>
    /// <param name="furnace">The furnace.</param>
    /// <param name="table">The synced furnace recipes.</param>
    /// <param name="now">Client time.</param>
    /// <returns>The meter share.</returns>
    public static float FlameShare(FurnaceView furnace, SmeltingTable table, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(furnace);
        ArgumentNullException.ThrowIfNull(table);
        if (furnace.FuelChargeMax == 0)
        {
            return 0f;
        }

        float charge = furnace.FuelCharge;
        if (furnace.IsLit && table.TryGetByInput(furnace.InputItemId, out SmeltingRecipe recipe))
        {
            charge -= recipe.FuelSmelts * furnace.ProgressAt(now);
        }

        return Math.Clamp(charge / furnace.FuelChargeMax, 0f, 1f);
    }

    private static void DrawGeometry(GeometryBatch batch, IVectorArtStore? art, FurnaceView furnace, ReadOnlySpan<ItemSlot> bag, int dragSlot, float ox, float oy, Vector2? mouse, DateTimeOffset now, float flameShare)
    {
        if (art is not null && art.TryGetStructure((byte)Carbon.Maps.Building.Structures.StructureType.Furnace, out CompiledStructureArt? furnaceArt) && furnaceArt.Shapes.Length > 0)
        {
            RectangleF icon = FurnaceLayout.HeaderIconRect(ox, oy);
            DrawStructureIcon(batch, furnace.IsLit && furnaceArt.OpenShapes.Length > 0 ? furnaceArt.OpenShapes : furnaceArt.Shapes, new Vector2(icon.X + (icon.Width * 0.5f), icon.Y + (icon.Height * 0.5f)), icon.Width);
        }

        DrawCloseGlyph(batch, FurnaceLayout.CloseRect(ox, oy));

        if (furnace.IsLit)
        {
            RectangleF input = FurnaceLayout.InputRect(ox, oy);
            batch.FillRadialGradient(new Vector2(input.X + (input.Width * 0.5f), FurnaceLayout.FlameRect(ox, oy).Y + 18f), 58f, s_glow, s_glow with { A = 0 });
        }

        DrawSlotItem(batch, art, FurnaceLayout.InputRect(ox, oy), furnace.InputItemId, 40f);
        DrawSlotItem(batch, art, FurnaceLayout.FuelRect(ox, oy), furnace.FuelItemId, 40f);
        DrawSlotItem(batch, art, FurnaceLayout.OutputRect(ox, oy), furnace.OutputItemId, 48f);
        DrawFlame(batch, FurnaceLayout.FlameRect(ox, oy), furnace.IsLit ? Math.Max(flameShare, 1f / 9f) : flameShare, furnace.IsLit || flameShare > 0f);
        DrawArrow(batch, FurnaceLayout.ArrowRect(ox, oy), furnace.ProgressAt(now));

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (i != dragSlot)
            {
                DrawSlotItem(batch, art, FurnaceLayout.BagRect(ox, oy, i), (ushort)bag[i].ItemId, 32f, backdrop: true);
            }
        }

        if (dragSlot >= 0 && dragSlot < bag.Length && mouse.HasValue && art is not null && art.TryGetItem(bag[dragSlot].ItemId, out CompiledItemVectorArt? dragged))
        {
            VectorRigRenderer.DrawItemIcon(batch, dragged, mouse.Value, 34f, alpha: 220);
        }
    }

    private static void DrawSlotItem(GeometryBatch batch, IVectorArtStore? art, RectangleF slot, ushort itemId, float size, bool backdrop = false)
    {
        if (itemId == 0 || art is null || !art.TryGetItem(itemId, out CompiledItemVectorArt? icon))
        {
            return;
        }

        Vector2 center = new(slot.X + (slot.Width * 0.5f), slot.Y + (slot.Height * 0.5f));
        if (backdrop)
        {
            ItemTierBackdrop.Draw(batch, icon, center, slot.Width);
        }

        VectorRigRenderer.DrawItemIcon(batch, icon, center, size);
    }

    private static void DrawStructureIcon(GeometryBatch batch, ReadOnlySpan<CompiledVectorShape> shapes, Vector2 center, float size)
    {
        // Structure art lives in a 32 x 32 tile box with its origin at the top-left corner.
        float scale = size / 32f;
        Vector2 origin = center - new Vector2(16f * scale, 16f * scale);
        BonePose pose = BonePose.Identity;
        for (int i = 0; i < shapes.Length; i++)
        {
            VectorRigRenderer.DrawShapeAt(batch, in shapes[i], in pose, origin, scale, scale, hitFlash: 0f, alpha: 255);
        }
    }

    // Lit cells rise from the bottom with the fuel share: a full flame is a fresh fuel unit. The ember bed glows while any
    // charge is left or a smelt burns, and turns to ash when the furnace is cold and empty.
    private static void DrawFlame(GeometryBatch batch, RectangleF rect, float share, bool embers)
    {
        int rows = s_flame.Length;
        int flameRows = rows - 1;
        float cell = MathF.Floor(rect.Width / s_flame[0].Length);
        int litRows = (int)MathF.Ceiling(Math.Clamp(share, 0f, 1f) * flameRows);
        for (int r = 0; r < rows; r++)
        {
            bool lit = flameRows - r <= litRows;
            string line = s_flame[r];
            for (int c = 0; c < line.Length; c++)
            {
                char px = line[c];
                if (px == '.')
                {
                    continue;
                }

                ColorRgba color = px == 'e'
                    ? (embers ? ((c & 1) == 0 ? s_ember : s_emberHot) : s_ash)
                    : !lit ? s_flameCold : px switch
                    {
                        'c' => s_flameCore,
                        'm' => s_flameMiddle,
                        _ => s_flameOuter,
                    };
                batch.FillRectangle(new RectangleF(rect.X + (c * cell), rect.Y + (r * cell), cell, cell), color);
            }
        }
    }

    // A two-colour pixel arrow (shaft and a 45-degree head) with a dark outline, filling left to right with the smelt.
    private static void DrawArrow(GeometryBatch batch, RectangleF rect, float progress)
    {
        float cell = MathF.Floor(rect.Width / ArrowCols);
        float top = rect.Y + MathF.Floor((rect.Height - (ArrowRows * cell)) * 0.5f);
        int filledCols = (int)MathF.Round(Math.Clamp(progress, 0f, 1f) * ArrowCols);
        for (int pass = 0; pass < 2; pass++)
        {
            float grow = pass == 0 ? 2f : 0f;
            for (int c = 0; c < ArrowCols; c++)
            {
                for (int r = 0; r < ArrowRows; r++)
                {
                    if (!IsArrowCell(c, r))
                    {
                        continue;
                    }

                    ColorRgba color = pass == 0 ? UiPalette.TextOutline : c < filledCols ? s_arrowFill : s_arrowEmpty;
                    batch.FillRectangle(new RectangleF(rect.X + (c * cell) - grow, top + (r * cell) - grow, cell + (2f * grow), cell + (2f * grow)), color);
                }
            }
        }
    }

    private static bool IsArrowCell(int c, int r)
    {
        const int Mid = ArrowRows / 2;
        return c < ArrowCols - ArrowHeadCols
            ? Math.Abs(r - Mid) <= 1
            : Math.Abs(r - Mid) <= ArrowCols - 1 - c;
    }

    // A pixel cross: two outlined diagonals of overlapping 3 px cells on a 2 px step.
    private static void DrawCloseGlyph(GeometryBatch batch, RectangleF rect)
    {
        const int Steps = 6;
        const float Step = 2f;
        float x = MathF.Floor(rect.X + ((rect.Width - (Steps * Step) - 3f) * 0.5f));
        float y = MathF.Floor(rect.Y + ((rect.Height - (Steps * Step) - 3f) * 0.5f));
        for (int pass = 0; pass < 2; pass++)
        {
            float grow = pass == 0 ? 1f : 0f;
            ColorRgba color = pass == 0 ? UiPalette.TextOutline : UiPalette.TextPrimary;
            for (int i = 0; i <= Steps; i++)
            {
                batch.FillRectangle(new RectangleF(x + (i * Step) - grow, y + (i * Step) - grow, 3f + (2f * grow), 3f + (2f * grow)), color);
                batch.FillRectangle(new RectangleF(x + ((Steps - i) * Step) - grow, y + (i * Step) - grow, 3f + (2f * grow), 3f + (2f * grow)), color);
            }
        }
    }

    private static void DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, FurnaceView furnace, ReadOnlySpan<ItemSlot> bag, int dragSlot, float ox, float oy, Vector2? mouse)
    {
        ColorRgba black = UiPalette.TextOutline;

        DrawCount(spriteBatch, font, furnace.InputCount, FurnaceLayout.InputRect(ox, oy), black);
        DrawCount(spriteBatch, font, furnace.FuelCount, FurnaceLayout.FuelRect(ox, oy), black);
        DrawCount(spriteBatch, font, furnace.OutputCount, FurnaceLayout.OutputRect(ox, oy), black);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (i != dragSlot && bag[i].Quantity > 1)
            {
                DrawCount(spriteBatch, font, bag[i].Quantity, FurnaceLayout.BagRect(ox, oy, i), black);
            }
        }

        // The only words in the window: the name of the item (or, over the header icon, the furnace) under the cursor.
        if (TryGetHoveredName(inventory, furnace, bag, dragSlot, ox, oy, mouse, out string? name, out RectangleF card, font))
        {
            spriteBatch.DrawOutlinedString(font, name, new Vector2(card.X + 8f, card.Y + 5f), UiPalette.TextWarm, black, 1, 1f);
        }
    }

    private static void DrawTooltipCard(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, IWorldInventoryView inventory, FurnaceView furnace, ReadOnlySpan<ItemSlot> bag, int dragSlot, float ox, float oy, Vector2? mouse)
    {
        if (TryGetHoveredName(inventory, furnace, bag, dragSlot, ox, oy, mouse, out _, out RectangleF card, font))
        {
            skin.DrawCard(spriteBatch, card, UiPalette.BorderOuter, bodyAlpha: 250);
        }
    }

    private static bool TryGetHoveredName(IWorldInventoryView inventory, FurnaceView furnace, ReadOnlySpan<ItemSlot> bag, int dragSlot, float ox, float oy, Vector2? mouse, [NotNullWhen(true)] out string? name, out RectangleF card, BitmapFont font)
    {
        name = null;
        card = default;
        if (dragSlot >= 0 || !mouse.HasValue)
        {
            return false;
        }

        RectangleF icon = FurnaceLayout.HeaderIconRect(ox, oy);
        bool header = icon.Contains(mouse.Value);
        RectangleF anchor = icon;
        if (header)
        {
            name = GameText.Get("structure.furnace");
        }
        else if (TryGetHovered(furnace, bag, ox, oy, mouse, out uint itemId, out anchor))
        {
            name = inventory.Items.GetDisplayName(itemId);
        }
        else
        {
            return false;
        }

        TextMeasureOutcome size = font.MeasureString(name, TextLayoutOptions.Default);
        card = TooltipRect(anchor, size.Width, size.Height, below: header);
        return true;
    }

    private static bool TryHit(RectangleF rect, ushort id, Vector2 mouse, ref uint itemId, ref RectangleF slot)
    {
        if (id == 0 || !rect.Contains(mouse))
        {
            return false;
        }

        itemId = id;
        slot = rect;
        return true;
    }

    // Centred above the anchor; the header icon sits at the window's top edge, so its card goes below it, left-aligned.
    private static RectangleF TooltipRect(RectangleF slot, float textWidth, float textHeight, bool below)
    {
        float w = MathF.Ceiling(textWidth) + 16f;
        float h = MathF.Ceiling(textHeight) + 10f;
        return below
            ? new RectangleF(slot.X, slot.Bottom + 4f, w, h)
            : new RectangleF(MathF.Floor(slot.X + ((slot.Width - w) * 0.5f)), slot.Y - h - 4f, w, h);
    }

    private static bool TryGetHovered(FurnaceView furnace, ReadOnlySpan<ItemSlot> bag, float ox, float oy, Vector2? mouse, out uint itemId, out RectangleF slot)
    {
        itemId = 0;
        slot = default;
        if (!mouse.HasValue)
        {
            return false;
        }

        Vector2 m = mouse.Value;
        if (TryHit(FurnaceLayout.InputRect(ox, oy), furnace.InputItemId, m, ref itemId, ref slot) ||
            TryHit(FurnaceLayout.FuelRect(ox, oy), furnace.FuelItemId, m, ref itemId, ref slot) ||
            TryHit(FurnaceLayout.OutputRect(ox, oy), furnace.OutputItemId, m, ref itemId, ref slot))
        {
            return true;
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            RectangleF rect = FurnaceLayout.BagRect(ox, oy, i);
            if (!bag[i].IsEmpty && rect.Contains(m))
            {
                itemId = bag[i].ItemId;
                slot = rect;
                return true;
            }
        }

        return false;
    }

    private static void DrawCount(SpriteBatch spriteBatch, BitmapFont font, int count, RectangleF slot, ColorRgba black)
    {
        if (count <= 0)
        {
            return;
        }

        string text = count.ToString(CultureInfo.InvariantCulture);
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default);
        spriteBatch.DrawOutlinedString(font, text, new Vector2(slot.Right - size.Width - 3f, slot.Bottom - size.Height - 1f), UiPalette.TextPrimary, black, 1, 1f);
    }
}
