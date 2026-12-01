// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
/// the client clock between pushes), the ingot slot, a status line, and the bag to load from. Layout lives in
/// <see cref="FurnaceLayout"/>; the server decides everything.
/// </summary>
public static class FurnaceModalWidget
{
    // An 8 x 8 pixel flame (rows top to bottom): '.' empty, 'o' outer, 'm' middle, 'c' core.
    private static readonly string[] s_flame =
    [
        "...o....",
        "...oo...",
        "..omo.o.",
        "..ommoo.",
        ".ommcmo.",
        ".omcccmo",
        ".omcccm.",
        "..oooo..",
    ];

    private const int ArrowCols = 22;
    private const int ArrowRows = 7;

    private static readonly ColorRgba s_flameOuter = new(234, 88, 12, 255);
    private static readonly ColorRgba s_flameMiddle = new(251, 146, 60, 255);
    private static readonly ColorRgba s_flameCore = new(254, 240, 138, 255);
    private static readonly ColorRgba s_flameCold = new(58, 50, 46, 255);
    private static readonly ColorRgba s_arrowFill = new(245, 158, 11, 255);
    private static readonly ColorRgba s_arrowShine = new(253, 230, 138, 255);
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
        DrawGeometry(geometryBatch, art, furnace, bag, dragSlot, ox, oy, mouse, now);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawText(spriteBatch, font, inventory, furnace, bag, dragSlot, ox, oy, now);
        spriteBatch.End();
    }

    /// <summary>Gets the locale key of the status line for <paramref name="furnace"/>.</summary>
    /// <param name="furnace">The furnace.</param>
    /// <param name="table">The synced furnace recipes.</param>
    /// <param name="outputMaxStack">Stack size of the item the input smelts into.</param>
    /// <returns>A key in the <c>[furnace]</c> section.</returns>
    public static string StatusKey(FurnaceView furnace, SmeltingTable table, int outputMaxStack)
    {
        ArgumentNullException.ThrowIfNull(furnace);
        ArgumentNullException.ThrowIfNull(table);
        if (furnace.InputCount == 0)
        {
            return furnace.OutputCount > 0 ? "furnace.status.done" : "furnace.status.empty";
        }

        if (!table.TryGetByInput(furnace.InputItemId, out SmeltingRecipe recipe))
        {
            return "furnace.status.cannot_smelt";
        }

        if (furnace.InputCount < recipe.InputQty)
        {
            return "furnace.status.need_more";
        }

        if (furnace.OutputCount > 0 && (furnace.OutputItemId != recipe.OutputItemId || furnace.OutputCount + recipe.OutputQty > outputMaxStack))
        {
            return "furnace.status.output_full";
        }

        if (furnace.IsLit)
        {
            return "furnace.status.smelting";
        }

        return recipe.FluxItemId != 0 && furnace.FuelItemId != recipe.FluxItemId ? "furnace.status.needs_flux" : "furnace.status.no_fuel";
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

    private static void DrawGeometry(GeometryBatch batch, IVectorArtStore? art, FurnaceView furnace, ReadOnlySpan<ItemSlot> bag, int dragSlot, float ox, float oy, Vector2? mouse, DateTimeOffset now)
    {
        if (art is not null && art.TryGetStructure((byte)Carbon.Maps.Building.Structures.StructureType.Furnace, out CompiledStructureArt? furnaceArt) && furnaceArt.Shapes.Length > 0)
        {
            DrawStructureIcon(batch, furnace.IsLit && furnaceArt.OpenShapes.Length > 0 ? furnaceArt.OpenShapes : furnaceArt.Shapes, new Vector2(ox + 34f, oy + 16f), 26f);
        }

        if (furnace.IsLit)
        {
            RectangleF input = FurnaceLayout.InputRect(ox, oy);
            batch.FillRadialGradient(new Vector2(input.X + (input.Width * 0.5f), FurnaceLayout.FlameRect(ox, oy).Y + 18f), 58f, s_glow, s_glow with { A = 0 });
        }

        DrawSlotItem(batch, art, FurnaceLayout.InputRect(ox, oy), furnace.InputItemId, 40f);
        DrawSlotItem(batch, art, FurnaceLayout.FuelRect(ox, oy), furnace.FuelItemId, 40f);
        DrawSlotItem(batch, art, FurnaceLayout.OutputRect(ox, oy), furnace.OutputItemId, 48f);
        DrawFlame(batch, FurnaceLayout.FlameRect(ox, oy), furnace.IsLit ? Math.Max(furnace.FuelShare, 1f / 8f) : furnace.FuelShare);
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

    // Lit cells rise from the bottom with the fuel share: a full flame is a fresh fuel unit, an empty one a cold furnace.
    private static void DrawFlame(GeometryBatch batch, RectangleF rect, float share)
    {
        int rows = s_flame.Length;
        float cell = MathF.Floor(rect.Width / s_flame[0].Length);
        int litRows = (int)MathF.Ceiling(Math.Clamp(share, 0f, 1f) * rows);
        for (int r = 0; r < rows; r++)
        {
            bool lit = rows - r <= litRows;
            string line = s_flame[r];
            for (int c = 0; c < line.Length; c++)
            {
                char px = line[c];
                if (px == '.')
                {
                    continue;
                }

                ColorRgba color = !lit ? s_flameCold : px switch
                {
                    'c' => s_flameCore,
                    'm' => s_flameMiddle,
                    _ => s_flameOuter,
                };
                batch.FillRectangle(new RectangleF(rect.X + (c * cell), rect.Y + (r * cell), cell, cell), color);
            }
        }
    }

    // A pixel arrow (shaft and head) that fills left to right with the smelt.
    private static void DrawArrow(GeometryBatch batch, RectangleF rect, float progress)
    {
        float cell = MathF.Floor(rect.Width / ArrowCols);
        float top = rect.Y + MathF.Floor((rect.Height - (ArrowRows * cell)) * 0.5f);
        int filledCols = (int)MathF.Round(Math.Clamp(progress, 0f, 1f) * ArrowCols);
        const int Mid = ArrowRows / 2;
        for (int c = 0; c < ArrowCols; c++)
        {
            for (int r = 0; r < ArrowRows; r++)
            {
                bool shaft = c < ArrowCols - 7 && r >= Mid - 1 && r <= Mid + 1;
                bool head = c >= ArrowCols - 7 && Math.Abs(r - Mid) <= (ArrowCols - 1 - c) / 2;
                if (!shaft && !head)
                {
                    continue;
                }

                ColorRgba color = c < filledCols ? (r == Mid - 1 || (head && r < Mid) ? s_arrowShine : s_arrowFill) : s_arrowEmpty;
                batch.FillRectangle(new RectangleF(rect.X + (c * cell), top + (r * cell), cell, cell), color);
            }
        }
    }

    private static void DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, FurnaceView furnace, ReadOnlySpan<ItemSlot> bag, int dragSlot, float ox, float oy, DateTimeOffset now)
    {
        ColorRgba black = UiPalette.TextOutline;
        ItemRules rules = inventory.Items.Rules;
        SmeltingTable table = rules.RecipeCatalog.Smelting;
        spriteBatch.DrawOutlinedString(font, GameText.Get("furnace.title"), new Vector2(ox + 54f, oy + 13f), UiPalette.TextWarm, black, 1, 1f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "X", FurnaceLayout.CloseRect(ox, oy), UiPalette.TextPrimary, black, 1f);

        RectangleF input = FurnaceLayout.InputRect(ox, oy);
        RectangleF fuel = FurnaceLayout.FuelRect(ox, oy);
        RectangleF output = FurnaceLayout.OutputRect(ox, oy);
        DrawLabel(spriteBatch, font, GameText.Get("furnace.slot.ore"), input, black);
        DrawLabel(spriteBatch, font, GameText.Get("furnace.slot.fuel"), fuel, black);
        DrawLabelAbove(spriteBatch, font, GameText.Get("furnace.slot.ingot"), output, black);
        DrawCount(spriteBatch, font, furnace.InputCount, input, black);
        DrawCount(spriteBatch, font, furnace.FuelCount, fuel, black);
        DrawCount(spriteBatch, font, furnace.OutputCount, output, black);

        int outputStack = 99;
        string item = string.Empty;
        float seconds = 0f;
        if (table.TryGetByInput(furnace.InputItemId, out SmeltingRecipe recipe))
        {
            outputStack = recipe.OutputMaxStack;
            item = inventory.Items.GetDisplayName(recipe.OutputItemId);
            seconds = recipe.SmeltSeconds;
        }

        string key = StatusKey(furnace, table, outputStack);
        float left = Math.Max(0f, seconds * (1f - furnace.ProgressAt(now)));
        string status = GameText.Format(
            key,
            new TextArg("item", item),
            new TextArg("count", recipe.InputQty),
            new TextArg("seconds", left.ToString("0.0", CultureInfo.InvariantCulture)));
        ColorRgba statusColor = furnace.IsLit ? UiPalette.TextWarm : key is "furnace.status.empty" or "furnace.status.done" ? UiPalette.TextMuted : UiPalette.DangerBorder;
        RectangleF arrow = FurnaceLayout.ArrowRect(ox, oy);
        spriteBatch.DrawOutlinedString(font, NineSliceUiSkin.TruncateToWidth(font, status, 290f, 1f), new Vector2(arrow.X - 6f, oy + 188f), statusColor, black, 1, 1f);
        if (seconds > 0f)
        {
            string per = GameText.Format(
                "furnace.per_ingot",
                new TextArg("count", recipe.InputQty),
                new TextArg("seconds", seconds.ToString("0", CultureInfo.InvariantCulture)),
                new TextArg("fuel", recipe.FuelSmelts));
            spriteBatch.DrawOutlinedString(font, NineSliceUiSkin.TruncateToWidth(font, per, 290f, 1f), new Vector2(arrow.X - 6f, oy + 210f), UiPalette.TextMuted, black, 1, 1f);
        }

        string help = NineSliceUiSkin.TruncateToWidth(font, GameText.Get("furnace.help"), FurnaceLayout.PanelW - 40f, 1f);
        TextMeasureOutcome helpSize = font.MeasureString(help, TextLayoutOptions.Default);
        spriteBatch.DrawOutlinedString(font, help, new Vector2(ox + MathF.Floor((FurnaceLayout.PanelW - helpSize.Width) * 0.5f), oy + FurnaceLayout.PanelH - 28f), UiPalette.TextMuted, black, 1, 1f);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (i != dragSlot && bag[i].Quantity > 1)
            {
                DrawCount(spriteBatch, font, bag[i].Quantity, FurnaceLayout.BagRect(ox, oy, i), black);
            }
        }
    }

    private static void DrawLabel(SpriteBatch spriteBatch, BitmapFont font, string text, RectangleF slot, ColorRgba black)
    {
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default);
        spriteBatch.DrawOutlinedString(font, text, new Vector2(slot.X - size.Width - 8f, slot.Y + ((slot.Height - size.Height) * 0.5f)), UiPalette.TextMuted, black, 1, 1f);
    }

    private static void DrawLabelAbove(SpriteBatch spriteBatch, BitmapFont font, string text, RectangleF slot, ColorRgba black)
    {
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default);
        spriteBatch.DrawOutlinedString(font, text, new Vector2(slot.X + ((slot.Width - size.Width) * 0.5f), slot.Y - size.Height - 6f), UiPalette.TextMuted, black, 1, 1f);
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
