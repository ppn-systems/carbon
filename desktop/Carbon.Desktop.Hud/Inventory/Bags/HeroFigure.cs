// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.ArtPixels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;

namespace Carbon.Desktop.Hud.Inventory.Bags;

/// <summary>The character beside the worn slots: its shadow, and the figure in the gear it wears and holds.</summary>
internal sealed class HeroFigure
{
    // Room asked of the batch for one figure, so that no flush falls between its mark and its measure.
    private const int FigureVertices = 16384;

    private const float FigureShadowHalfWidth = 34f;
    private const float FigureShadowHalfHeight = 6f;

    private static readonly ColorRgba s_figureShadow = new(18, 22, 40, 170);

    // What was measured last, and where the figure stands for it: measured again only when what it shows changes.
    private (CompiledVectorRig? Rig, CompiledItemVectorArt? Weapon, VisualEquipmentLoadout Worn, RectangleF Well) _shown;
    private (Vector2 Feet, float Height) _place;

    public void Draw(GeometryBatch batch, ICharacterProfile profile, IWorldInventoryView inventory, IVectorArtLibrary? art, in RectangleF doll,
        float animTime)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        if (art is not null &&
            CharacterLookResolver.TryResolve(
                art, profile.Races.Current, profile.LocalPlayerLook, out CompiledVectorRig? heroRig, out CharacterPalette palette) &&
            heroRig is not null)
        {
            ItemSlot activeItem = inventory.SelectedHotbarSlot < slots.Length ? slots[inventory.SelectedHotbarSlot] : ItemSlot.Empty;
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

            (CompiledVectorRig?, CompiledItemVectorArt?, VisualEquipmentLoadout, RectangleF) shows = (heroRig, weaponArt, loadout, doll);
            bool known = shows.Equals(_shown);
            (Vector2 feet, float height) = known ? _place : HeroFigureFit.Full(in doll, weaponArt is not null);
            using ArtPixelScope scope = InterfaceArt.Scope(batch);
            int before = batch.BeginVeil(FigureVertices);
            DrawFigureShadow(batch, batch.SnapToArtPixel(feet), height / HeroFigureFit.FullHeight);
            int mark = batch.BeginVeil(0);
            InterfaceArt.Figure(batch, heroRig, feet, height, Direction8.South, art, animTime, palette, loadout, weaponArt);
            if (known)
            {
                return;
            }

            // First frame of what it now shows: measured at its full height, taken back and drawn again where it fits.
            _shown = shows;
            _place = HeroFigureFit.Fit(in doll, weaponArt is not null, batch.BoundsSince(mark));
            batch.DiscardSince(before);
            DrawFigureShadow(batch, batch.SnapToArtPixel(_place.Feet), _place.Height / HeroFigureFit.FullHeight);
            InterfaceArt.Figure(batch, heroRig, _place.Feet, _place.Height, Direction8.South, art, animTime, palette, loadout, weaponArt);
        }
    }

    // A flat oval of square cells: no smooth circle under a figure (docs/art/look.md rule 1).
    private static void DrawFigureShadow(GeometryBatch batch, Vector2 feet, float share)
    {
        const float cell = 2f;
        for (float y = -FigureShadowHalfHeight; y < FigureShadowHalfHeight; y += cell)
        {
            float row = (y + (cell * 0.5f)) / FigureShadowHalfHeight;
            float half = MathF.Round(FigureShadowHalfWidth * share * MathF.Sqrt(1f - (row * row)) / cell) * cell;
            batch.FillRectangle(new RectangleF(feet.X - half, feet.Y + y, half * 2f, cell), s_figureShadow);
        }
    }
}
