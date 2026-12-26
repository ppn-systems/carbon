// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;
using Carbon.Graphics.Batching.ArtPixels;
using Carbon.Desktop.VectorArt.Interface;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>The character beside the worn slots: its shadow, and the figure in the gear it wears and holds.</summary>
internal static class HeroFigure
{
    private const float FigureHeight = 148f;
    private const float FigureFootInset = 16f;
    private const float FigureShadowHalfWidth = 34f;
    private const float FigureShadowHalfHeight = 6f;
    private const float FigureShift = 13f;

    private static readonly ColorRgba s_figureShadow = new(18, 22, 40, 170);

    public static void Draw(GeometryBatch batch, IWorldReadModel world, IVectorArtLibrary? art, in RectangleF doll, float animTime)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        if (art is not null &&
            CharacterLookResolver.TryResolve(
                art, world.Races.Current, world.LocalPlayerLook, out CompiledVectorRig? heroRig, out CharacterPalette palette) &&
            heroRig is not null)
        {
            ItemSlot activeItem = world.SelectedHotbarSlot < slots.Length ? slots[world.SelectedHotbarSlot] : ItemSlot.Empty;
            CompiledItemVectorArt? weaponArt = null;
            if (!activeItem.IsEmpty)
            {
                _ = art.TryGetItem(activeItem.ItemId, out weaponArt);
            }

            VisualEquipmentLoadout loadout = new(
                PlayerInventoryLayout.HeadSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.HeadSlot].ItemId : (ushort)0,
                PlayerInventoryLayout.ChestSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.ChestSlot].ItemId : (ushort)0,
                PlayerInventoryLayout.LegsSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.LegsSlot].ItemId : (ushort)0,
                PlayerInventoryLayout.FeetSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.FeetSlot].ItemId : (ushort)0,
                (ushort)activeItem.ItemId,
                ItemEnhancementPolicy.GetUpgradeLevel(in activeItem));

            // Left of the middle, so a held tool stays in the card.
            Vector2 pedPos = new(doll.X + MathF.Floor(doll.Width * 0.5f) - FigureShift, doll.Bottom - FigureFootInset);
            using ArtPixelScope scope = InterfaceArt.Scope(batch);
            DrawFigureShadow(batch, batch.SnapToArtPixel(pedPos));
            InterfaceArt.Figure(batch, heroRig, pedPos, FigureHeight, Direction8.South, art, animTime, palette, loadout, weaponArt);
        }
    }

    // A flat oval of square cells: no smooth circle under a figure (docs/art/look.md rule 1).
    private static void DrawFigureShadow(GeometryBatch batch, Vector2 feet)
    {
        const float cell = 2f;
        for (float y = -FigureShadowHalfHeight; y < FigureShadowHalfHeight; y += cell)
        {
            float share = (y + (cell * 0.5f)) / FigureShadowHalfHeight;
            float half = MathF.Round(FigureShadowHalfWidth * MathF.Sqrt(1f - (share * share)) / cell) * cell;
            batch.FillRectangle(new RectangleF(feet.X - half, feet.Y + y, half * 2f, cell), s_figureShadow);
        }
    }
}
