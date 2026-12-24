// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Hud.Inventory;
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
        DrawText(spriteBatch, font, chest, bag, dragBagSlot, dragChestSlot, ox, oy, mouse, pointerDown);
        spriteBatch.End();
    }

    /// <summary>Finds the chest or bag item under <paramref name="mouse"/>.</summary>
    internal static bool TryGetHovered(
        Vector2 mouse, ChestView chest, IWorldInventoryView inventory, int viewportWidth, int viewportHeight,
        out ItemSlot item, out RectangleF anchor)
    {
        int capacity = chest.Capacity;
        ChestTarget target = ChestLayout.HitTest(mouse, viewportWidth, viewportHeight, out int index, capacity);
        (float ox, float oy) = ChestLayout.Origin(viewportWidth, viewportHeight, capacity);
        item = ItemSlot.Empty;
        anchor = default;
        if (target == ChestTarget.ChestSlot && index < chest.Slots.Length)
        {
            item = chest.Slots[index];
            anchor = ChestLayout.ChestSlotRect(ox, oy, index, capacity);
        }
        else if (target == ChestTarget.BagSlot)
        {
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            inventory.CopyInventorySlots(bag);
            item = bag[index];
            anchor = ChestLayout.BagRect(ox, oy, index, capacity);
        }

        return !item.IsEmpty;
    }

    /// <summary>Gets the window's bounds, which the item card keeps to.</summary>
    internal static RectangleF Window(int viewportWidth, int viewportHeight, int capacity)
    {
        (float ox, float oy) = ChestLayout.Origin(viewportWidth, viewportHeight, capacity);
        return WindowRect(ox, oy, capacity);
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
        RectangleF takeAll = ChestLayout.TakeAllRect(ox, oy);
        UiButton.Draw(spriteBatch, skin, in takeAll, UiButtonKind.Secondary, UiButton.Resolve(in takeAll, mouse, pointerDown));
        RectangleF store = ChestLayout.StoreMatchingRect(ox, oy);
        UiButton.Draw(spriteBatch, skin, in store, UiButtonKind.Secondary, UiButton.Resolve(in store, mouse, pointerDown));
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
        ChestView chest,
        ReadOnlySpan<ItemSlot> bag,
        int dragBagSlot,
        int dragChestSlot,
        float ox,
        float oy,
        Vector2? mouse,
        bool pointerDown)
    {
        ColorRgba black = UiPalette.TextOutline;
        RectangleF takeAll = ChestLayout.TakeAllRect(ox, oy);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("chest.take_all"), in takeAll, UiButton.Resolve(in takeAll, mouse, pointerDown));
        RectangleF store = ChestLayout.StoreMatchingRect(ox, oy);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("chest.store_matching"), in store, UiButton.Resolve(in store, mouse, pointerDown));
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
