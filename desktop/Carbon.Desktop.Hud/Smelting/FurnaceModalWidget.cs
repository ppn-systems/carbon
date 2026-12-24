// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Smelting;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Hud.Smelting;

/// <summary>
/// Draws the furnace window (ADR-053) from the server's last <see cref="FurnaceView"/>: the ore slot over a pixel flame
/// meter (the burned fuel not yet spent) over the fuel slot, a pixel arrow that fills while a smelt burns (advanced on
/// the client clock between pushes), the ingot slot, and the bag to load from. Words are kept to short muted captions
/// (Ore, Fuel, Ingots), the seconds left on the current smelt, what the slots take, why a cold furnace stopped, and item names (and the furnace name
/// over the header icon) in a hover tooltip. Layout lives in <see cref="FurnaceLayout"/>; the server decides everything.
/// </summary>
public static class FurnaceModalWidget
{
    private static readonly CachedText s_timeLeft = new();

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
    /// <param name="pointerDown">Whether the left button is held.</param>
    public static void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        IVectorArtLibrary? art,
        Matrix4x4 screenProj,
        IWorldInventoryView inventory,
        FurnaceView furnace,
        int dragSlot,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        DateTimeOffset now,
        float backdropFade = 1f,
        bool pointerDown = false)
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
        UiWindowFrame.DrawScrim(geometryBatch, viewportWidth, viewportHeight, backdropFade);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawSkin(spriteBatch, skin, inventory, furnace, bag, dragSlot, ox, oy, mouse, pointerDown);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        DrawGeometry(geometryBatch, art, furnace, bag, dragSlot, ox, oy, mouse, now, FlameShare(furnace, inventory.Items.Rules.RecipeCatalog.Smelting, now));
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawTooltipCard(spriteBatch, skin, font, inventory, furnace, bag, dragSlot, ox, oy, mouse, viewportWidth, viewportHeight);
        DrawText(spriteBatch, font, inventory, furnace, bag, dragSlot, ox, oy, mouse, now, viewportWidth, viewportHeight);
        spriteBatch.End();
    }

    private static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldInventoryView inventory, FurnaceView furnace, ReadOnlySpan<ItemSlot> bag, int dragSlot, float ox, float oy, Vector2? mouse, bool pointerDown)
    {
        RectangleF close = FurnaceLayout.CloseRect(ox, oy);
        UiWindowFrame.Draw(spriteBatch, skin, WindowRect(ox, oy), UiButton.Resolve(in close, mouse, pointerDown));
        UiSurface.DrawCard(spriteBatch, skin, FurnaceLayout.FurnaceCard(ox, oy));
        UiSurface.DrawCard(spriteBatch, skin, FurnaceLayout.BagCard(ox, oy));

        DrawFurnaceSlot(spriteBatch, skin, FurnaceLayout.InputRect(ox, oy), furnace.InputItemId == 0, mouse, dragSlot >= 0);
        DrawFurnaceSlot(spriteBatch, skin, FurnaceLayout.FuelRect(ox, oy), furnace.FuelItemId == 0, mouse, dragSlot >= 0);
        DrawFurnaceSlot(spriteBatch, skin, FurnaceLayout.OutputRect(ox, oy), furnace.OutputItemId == 0, mouse, highlightDrop: false);

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            RectangleF slot = FurnaceLayout.BagRect(ox, oy, i);
            bool hover = mouse.HasValue && slot.Contains(mouse.Value) && !bag[i].IsEmpty;
            ItemRarity rarity = bag[i].IsEmpty ? ItemRarity.Common : ItemRarityColors.GetRarity(inventory.Items.Rules, bag[i].ItemId);
            ColorRgba accent = i == dragSlot ? UiPalette.Ember : rarity != ItemRarity.Common ? ItemRarityColors.GetBorder(rarity) : default;
            UiSurface.DrawSlot(spriteBatch, skin, in slot, bag[i].IsEmpty || i == dragSlot, hover, accent);
        }
    }

    // A furnace slot under a dragged item shows the drop bar, so the target is not told by the fill alone.
    private static void DrawFurnaceSlot(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF rect, bool empty, Vector2? mouse, bool highlightDrop)
    {
        bool hover = mouse.HasValue && rect.Contains(mouse.Value);
        UiSurface.DrawSlot(spriteBatch, skin, in rect, empty, hover, hover && highlightDrop ? UiPalette.Ember : default);
    }

    private static RectangleF WindowRect(float ox, float oy) => new(ox, oy, FurnaceLayout.PanelW, FurnaceLayout.PanelH);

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

    private static void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, FurnaceView furnace, ReadOnlySpan<ItemSlot> bag, int dragSlot, float ox, float oy, Vector2? mouse, DateTimeOffset now, float flameShare)
    {
        if (art is not null && art.TryGetStructure((byte)Carbon.Maps.Building.Structures.StructureKind.Furnace, out CompiledStructureArt? furnaceArt) && furnaceArt.Shapes.Length > 0)
        {
            RectangleF icon = FurnaceLayout.HeaderIconRect(ox, oy);
            DrawStructureIcon(batch, furnace.IsLit && furnaceArt.OpenShapes.Length > 0 ? furnaceArt.OpenShapes : furnaceArt.Shapes, new Vector2(icon.X + (icon.Width * 0.5f), icon.Y + (icon.Height * 0.5f)), icon.Width);
        }

        UiWindowFrame.DrawCloseGlyph(batch, WindowRect(ox, oy));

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

    private static void DrawSlotItem(GeometryBatch batch, IVectorArtLibrary? art, RectangleF slot, ushort itemId, float size, bool backdrop = false)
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

    /// <summary>Gets the whole seconds left on the current smelt, or -1 when nothing smelts.</summary>
    internal static int SecondsLeft(FurnaceView furnace, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(furnace);
        return !furnace.IsLit || furnace.SmeltSeconds <= 0f
            ? -1
            : (int)MathF.Ceiling(furnace.SmeltSeconds * (1f - furnace.ProgressAt(now)));
    }

    private static void DrawCaptions(SpriteBatch spriteBatch, BitmapFont font, FurnaceView furnace, float ox, float oy, DateTimeOffset now, ColorRgba black)
    {
        DrawRightAligned(spriteBatch, font, GameText.Get("furnace.slot.ore"), FurnaceLayout.SideCaptionRect(FurnaceLayout.InputRect(ox, oy)), black);
        DrawRightAligned(spriteBatch, font, GameText.Get("furnace.slot.fuel"), FurnaceLayout.SideCaptionRect(FurnaceLayout.FuelRect(ox, oy)), black);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("furnace.slot.output"), FurnaceLayout.OutputCaptionRect(ox, oy), UiPalette.TextMuted, black, UiMetrics.BodyScale);
        int secondsLeft = SecondsLeft(furnace, now);
        if (secondsLeft >= 0)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, s_timeLeft.Format("furnace.time_left", new TextArg("seconds", secondsLeft)), FurnaceLayout.TimeLeftRect(ox, oy), UiPalette.TextWarm, black, UiMetrics.BodyScale);
        }
    }

    /// <summary>
    /// Gets why the furnace does not work (a text key), mirroring the order the server's <see cref="FurnaceSmelter"/>
    /// checks in; <see langword="null"/> while it is lit or has all it needs.
    /// </summary>
    internal static string? StoppedKey(FurnaceView furnace, SmeltingTable table)
    {
        if (furnace.IsLit)
        {
            return null;
        }

        if (furnace.InputCount == 0 ||
            !table.TryGetByInput(furnace.InputItemId, out SmeltingRecipe recipe) ||
            furnace.InputCount < recipe.InputQty)
        {
            return "furnace.stopped.no_ore";
        }

        if (furnace.OutputCount > 0 && furnace.OutputItemId != recipe.OutputItemId)
        {
            return "furnace.stopped.output_other";
        }

        if (furnace.OutputCount + recipe.OutputQty > recipe.OutputMaxStack)
        {
            return "furnace.stopped.output_full";
        }

        int fuel = furnace.FuelCharge + (furnace.FuelCount * table.FuelSmeltsOf(furnace.FuelItemId));
        return fuel < recipe.FuelSmelts ? "furnace.stopped.no_fuel" : null;
    }

    private static void DrawStatus(SpriteBatch spriteBatch, BitmapFont font, FurnaceView furnace, SmeltingTable table, float ox, float oy, ColorRgba black)
    {
        DrawLine(spriteBatch, font, GameText.Get("furnace.accepts"), FurnaceLayout.AcceptsRect(ox, oy), UiPalette.TextMuted, black);
        if (StoppedKey(furnace, table) is string stopped)
        {
            DrawLine(spriteBatch, font, GameText.Get(stopped), FurnaceLayout.StoppedRect(ox, oy), UiPalette.TextWarm, black);
        }
    }

    private static void DrawLine(SpriteBatch spriteBatch, BitmapFont font, string text, RectangleF box, ColorRgba color, ColorRgba black) =>
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, text, new Vector2(box.X, box.Y), box.Width, color, black, UiMetrics.BodyScale);

    private static void DrawRightAligned(SpriteBatch spriteBatch, BitmapFont font, string text, RectangleF box, ColorRgba black)
    {
        string shown = NineSliceUiSkin.TruncateToWidth(font, text, box.Width, UiMetrics.BodyScale);
        TextMeasureOutcome size = font.MeasureString(shown, TextLayoutOptions.Default, UiMetrics.BodyScale);
        spriteBatch.DrawOutlinedString(font, shown, new Vector2(box.Right - size.Width, box.Y + MathF.Floor((box.Height - size.Height) * 0.5f)), UiPalette.TextMuted, black, 1, UiMetrics.BodyScale);
    }

    private static void DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, FurnaceView furnace, ReadOnlySpan<ItemSlot> bag, int dragSlot, float ox, float oy, Vector2? mouse, DateTimeOffset now, int viewportWidth, int viewportHeight)
    {
        ColorRgba black = UiPalette.TextOutline;
        float titleX = FurnaceLayout.HeaderIconRect(ox, oy).Right + UiMetrics.Space2;
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("structure.furnace"), titleX, oy, FurnaceLayout.CloseRect(ox, oy).X - titleX);

        DrawCount(spriteBatch, font, furnace.InputCount, FurnaceLayout.InputRect(ox, oy), black);
        DrawCount(spriteBatch, font, furnace.FuelCount, FurnaceLayout.FuelRect(ox, oy), black);
        DrawCount(spriteBatch, font, furnace.OutputCount, FurnaceLayout.OutputRect(ox, oy), black);
        DrawCaptions(spriteBatch, font, furnace, ox, oy, now, black);
        DrawStatus(spriteBatch, font, furnace, inventory.Items.Rules.RecipeCatalog.Smelting, ox, oy, black);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (i != dragSlot && bag[i].Quantity > 1)
            {
                DrawCount(spriteBatch, font, bag[i].Quantity, FurnaceLayout.BagRect(ox, oy, i), black);
            }
        }

        // The name of the item (or, over the header icon, the furnace) under the cursor.
        if (TryGetHoveredName(inventory, furnace, bag, dragSlot, ox, oy, mouse, out string? name, out RectangleF card, font, viewportWidth, viewportHeight))
        {
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, name, new Vector2(card.X + 8f, card.Y + 5f), card.Width - 15f, UiPalette.TextWarm, black, UiMetrics.BodyScale);
        }
    }

    private static void DrawTooltipCard(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, IWorldInventoryView inventory, FurnaceView furnace, ReadOnlySpan<ItemSlot> bag, int dragSlot, float ox, float oy, Vector2? mouse, int viewportWidth, int viewportHeight)
    {
        if (TryGetHoveredName(inventory, furnace, bag, dragSlot, ox, oy, mouse, out _, out RectangleF card, font, viewportWidth, viewportHeight))
        {
            skin.DrawFill(spriteBatch, in card, UiPalette.GlassWindow);
            skin.DrawOutline(spriteBatch, in card, UiPalette.Hairline);
        }
    }

    private static bool TryGetHoveredName(IWorldInventoryView inventory, FurnaceView furnace, ReadOnlySpan<ItemSlot> bag, int dragSlot, float ox, float oy, Vector2? mouse, [NotNullWhen(true)] out string? name, out RectangleF card, BitmapFont font, int viewportWidth, int viewportHeight)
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

        TextMeasureOutcome size = font.MeasureString(name, TextLayoutOptions.Default, UiMetrics.BodyScale);
        Vector2 chip = new(MathF.Ceiling(size.Width) + 16f, MathF.Ceiling(size.Height) + 10f);
        card = TooltipPlacement.Place(chip, in anchor, WindowRect(ox, oy), viewportWidth, viewportHeight);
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

        Span<char> buf = stackalloc char[16];
        if (!count.TryFormat(buf, out int len, provider: CultureInfo.InvariantCulture))
        {
            return;
        }

        ReadOnlySpan<char> text = buf[..len];
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.BodyScale);
        spriteBatch.DrawOutlinedString(font, text, new Vector2(slot.Right - size.Width - 3f, slot.Bottom - size.Height - 1f), UiPalette.TextPrimary, black, 1, UiMetrics.BodyScale);
    }
}
