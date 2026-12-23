// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Hud.Storage;

/// <summary>
/// Draws the 27-slot single or 54-slot double storage chest modal (ADR-072) from the server's latest
/// <see cref="ChestView"/> and the local player's bag, supporting click-to-transfer and drag-between-slots without
/// holding mutable static state.
/// </summary>
public static class ChestModalWidget
{
    /// <summary>Draws the chest window in three passes (frames, vector icons, counts &amp; tooltips).</summary>
    public static void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        IVectorArtLibrary? art,
        Matrix4x4 screenProj,
        IWorldInventoryView inventory,
        ChestView chest,
        int dragBagSlot,
        int dragChestSlot,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        float backdropFade = 1f,
        bool pointerDown = false)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(chest);

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
        int capacity = chest.Capacity;
        (float ox, float oy) = ChestLayout.Origin(viewportWidth, viewportHeight, capacity);

        geometryBatch.Begin(screenProj);
        UiWindowFrame.DrawScrim(geometryBatch, viewportWidth, viewportHeight, backdropFade);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawSkin(spriteBatch, skin, inventory, chest, bag, dragBagSlot, dragChestSlot, ox, oy, mouse, pointerDown);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        DrawGeometry(geometryBatch, art, chest, bag, dragBagSlot, dragChestSlot, ox, oy, mouse);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawTooltipCard(spriteBatch, skin, font, inventory, chest, bag, dragBagSlot, dragChestSlot, ox, oy, mouse, viewportWidth, viewportHeight);
        DrawText(spriteBatch, font, inventory, chest, bag, dragBagSlot, dragChestSlot, ox, oy, mouse, viewportWidth, viewportHeight);
        spriteBatch.End();
    }

    private static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldInventoryView inventory,
        ChestView chest,
        ReadOnlySpan<ItemSlot> bag,
        int dragBagSlot,
        int dragChestSlot,
        float ox,
        float oy,
        Vector2? mouse,
        bool pointerDown)
    {
        int capacity = chest.Capacity;
        RectangleF close = ChestLayout.CloseRect(ox, oy);
        UiWindowFrame.Draw(spriteBatch, skin, WindowRect(ox, oy, capacity), UiButton.Resolve(in close, mouse, pointerDown));
        UiSurface.DrawCard(spriteBatch, skin, ChestLayout.ChestCard(ox, oy, capacity));
        UiSurface.DrawCard(spriteBatch, skin, ChestLayout.BagCard(ox, oy, capacity));

        int chestSlots = Math.Min(ChestLayout.ChestSlots(capacity), chest.Slots.Length);
        for (int i = 0; i < chestSlots; i++)
        {
            RectangleF rect = ChestLayout.ChestSlotRect(ox, oy, i, capacity);
            bool hover = mouse.HasValue && rect.Contains(mouse.Value) && (!chest.Slots[i].IsEmpty || dragBagSlot >= 0);
            DrawSlot(spriteBatch, skin, inventory, in rect, chest.Slots[i], hover, i == dragChestSlot);
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            RectangleF rect = ChestLayout.BagRect(ox, oy, i, capacity);
            bool hover = mouse.HasValue && rect.Contains(mouse.Value) && (!bag[i].IsEmpty || dragChestSlot >= 0);
            DrawSlot(spriteBatch, skin, inventory, in rect, bag[i], hover, i == dragBagSlot);
        }
    }

    private static void DrawSlot(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldInventoryView inventory, in RectangleF rect, in ItemSlot slot, bool hover, bool dragged)
    {
        ItemRarity rarity = slot.IsEmpty ? ItemRarity.Common : ItemRarityColors.GetRarity(inventory.Items.Rules, slot.ItemId);
        ColorRgba accent = dragged ? UiPalette.Ember : rarity != ItemRarity.Common ? ItemRarityColors.GetBorder(rarity) : default;
        UiSurface.DrawSlot(spriteBatch, skin, in rect, slot.IsEmpty || dragged, hover, accent);
    }

    private static RectangleF WindowRect(float ox, float oy, int capacity) =>
        new(ox, oy, ChestLayout.PanelW, ChestLayout.PanelHeight(capacity));

    private static void DrawGeometry(
        GeometryBatch batch,
        IVectorArtLibrary? art,
        ChestView chest,
        ReadOnlySpan<ItemSlot> bag,
        int dragBagSlot,
        int dragChestSlot,
        float ox,
        float oy,
        Vector2? mouse)
    {
        if (art is not null && art.TryGetStructure((byte)StructureKind.WoodChest, out CompiledStructureArt? chestArt) && chestArt.Shapes.Length > 0)
        {
            RectangleF icon = ChestLayout.HeaderIconRect(ox, oy);
            DrawStructureIcon(batch, chestArt.Shapes, new Vector2(icon.X + (icon.Width * 0.5f), icon.Y + (icon.Height * 0.5f)), icon.Width);
        }

        UiWindowFrame.DrawCloseGlyph(batch, WindowRect(ox, oy, chest.Capacity));

        int capacity = chest.Capacity;
        float iconSize = chest.IsDouble ? 28f : 32f;
        int chestSlots = Math.Min(ChestLayout.ChestSlots(capacity), chest.Slots.Length);
        for (int i = 0; i < chestSlots; i++)
        {
            if (i != dragChestSlot && !chest.Slots[i].IsEmpty)
            {
                DrawSlotItem(batch, art, ChestLayout.ChestSlotRect(ox, oy, i, capacity), chest.Slots[i].ItemId, iconSize);
            }
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (i != dragBagSlot && !bag[i].IsEmpty)
            {
                DrawSlotItem(batch, art, ChestLayout.BagRect(ox, oy, i, capacity), bag[i].ItemId, iconSize);
            }
        }

        uint draggedItemId = dragBagSlot >= 0 && dragBagSlot < bag.Length ? bag[dragBagSlot].ItemId
            : dragChestSlot >= 0 && dragChestSlot < chest.Slots.Length ? chest.Slots[dragChestSlot].ItemId
            : 0u;
        if (draggedItemId != 0u && mouse.HasValue && art is not null && art.TryGetItem(draggedItemId, out CompiledItemVectorArt? dragged))
        {
            VectorRigRenderer.DrawItemIcon(batch, dragged, mouse.Value, 34f, alpha: 220);
        }
    }

    private static void DrawSlotItem(GeometryBatch batch, IVectorArtLibrary? art, RectangleF slot, uint itemId, float size)
    {
        if (itemId == 0 || art is null || !art.TryGetItem(itemId, out CompiledItemVectorArt? icon))
        {
            return;
        }

        Vector2 center = new(slot.X + (slot.Width * 0.5f), slot.Y + (slot.Height * 0.5f));
        ItemTierBackdrop.Draw(batch, icon, center, slot.Width);
        VectorRigRenderer.DrawItemIcon(batch, icon, center, size);
    }

    private static void DrawStructureIcon(GeometryBatch batch, ReadOnlySpan<CompiledVectorShape> shapes, Vector2 center, float size)
    {
        float scale = size / 32f;
        Vector2 origin = center - new Vector2(16f * scale, 16f * scale);
        BonePose pose = BonePose.Identity;
        for (int i = 0; i < shapes.Length; i++)
        {
            VectorRigRenderer.DrawShapeAt(batch, in shapes[i], in pose, origin, scale, scale, hitFlash: 0f, alpha: 255);
        }
    }

    private static void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldInventoryView inventory,
        ChestView chest,
        ReadOnlySpan<ItemSlot> bag,
        int dragBagSlot,
        int dragChestSlot,
        float ox,
        float oy,
        Vector2? mouse,
        int viewportWidth,
        int viewportHeight)
    {
        ColorRgba black = UiPalette.TextOutline;
        RectangleF titleRect = ChestLayout.TitleRect(ox, oy);
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get(chest.IsDouble ? "chest.double_title" : "structure.wood_chest"), titleRect.X, oy, titleRect.Width);

        int capacity = chest.Capacity;
        int chestSlots = Math.Min(ChestLayout.ChestSlots(capacity), chest.Slots.Length);
        for (int i = 0; i < chestSlots; i++)
        {
            if (i != dragChestSlot && !chest.Slots[i].IsEmpty && chest.Slots[i].Quantity > 1)
            {
                DrawCount(spriteBatch, font, chest.Slots[i].Quantity, ChestLayout.ChestSlotRect(ox, oy, i, capacity), black);
            }
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (i != dragBagSlot && !bag[i].IsEmpty && bag[i].Quantity > 1)
            {
                DrawCount(spriteBatch, font, bag[i].Quantity, ChestLayout.BagRect(ox, oy, i, capacity), black);
            }
        }

        if (TryGetHoveredName(inventory, chest, bag, dragBagSlot, dragChestSlot, ox, oy, mouse, out string? name, out RectangleF card, font, viewportWidth, viewportHeight))
        {
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, name, new Vector2(card.X + 8f, card.Y + 5f), card.Width - 16f + 1f, UiPalette.TextWarm, black, UiMetrics.BodyScale);
        }
    }

    private static void DrawTooltipCard(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        IWorldInventoryView inventory,
        ChestView chest,
        ReadOnlySpan<ItemSlot> bag,
        int dragBagSlot,
        int dragChestSlot,
        float ox,
        float oy,
        Vector2? mouse,
        int viewportWidth,
        int viewportHeight)
    {
        if (TryGetHoveredName(inventory, chest, bag, dragBagSlot, dragChestSlot, ox, oy, mouse, out _, out RectangleF card, font, viewportWidth, viewportHeight))
        {
            skin.DrawFill(spriteBatch, in card, UiPalette.GlassWindow);
            skin.DrawOutline(spriteBatch, in card, UiPalette.Hairline);
        }
    }

    private static bool TryGetHoveredName(
        IWorldInventoryView inventory,
        ChestView chest,
        ReadOnlySpan<ItemSlot> bag,
        int dragBagSlot,
        int dragChestSlot,
        float ox,
        float oy,
        Vector2? mouse,
        [NotNullWhen(true)] out string? name,
        out RectangleF card,
        BitmapFont font,
        int viewportWidth,
        int viewportHeight)
    {
        name = null;
        card = default;
        if (dragBagSlot >= 0 || dragChestSlot >= 0 || !mouse.HasValue)
        {
            return false;
        }

        Vector2 m = mouse.Value;
        int capacity = chest.Capacity;
        int chestSlots = Math.Min(ChestLayout.ChestSlots(capacity), chest.Slots.Length);
        for (int i = 0; i < chestSlots; i++)
        {
            RectangleF rect = ChestLayout.ChestSlotRect(ox, oy, i, capacity);
            if (!chest.Slots[i].IsEmpty && rect.Contains(m))
            {
                name = inventory.Items.GetDisplayName(chest.Slots[i].ItemId);
                card = TooltipRect(font, name, in rect, WindowRect(ox, oy, capacity), viewportWidth, viewportHeight);
                return true;
            }
        }

        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            RectangleF rect = ChestLayout.BagRect(ox, oy, i, capacity);
            if (!bag[i].IsEmpty && rect.Contains(m))
            {
                name = inventory.Items.GetDisplayName(bag[i].ItemId);
                card = TooltipRect(font, name, in rect, WindowRect(ox, oy, capacity), viewportWidth, viewportHeight);
                return true;
            }
        }

        return false;
    }

    private static RectangleF TooltipRect(BitmapFont font, string name, in RectangleF slot, in RectangleF window, int viewportWidth, int viewportHeight)
    {
        TextMeasureOutcome size = font.MeasureString(name, TextLayoutOptions.Default, UiMetrics.BodyScale);
        Vector2 card = new(MathF.Ceiling(size.Width) + 16f, MathF.Ceiling(size.Height) + 10f);
        return TooltipPlacement.Place(card, in slot, in window, viewportWidth, viewportHeight);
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
