// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Definitions;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>Drops as the world paints them, on patches of ground, for the item sheets (prompt 310).</summary>
internal static class DropSample
{
    /// <summary>One art pixel in world units, and the screen pixels it takes in a game window.</summary>
    public const float ArtPixel = 1.5f;

    public const float Zoom = 2f / ArtPixel;

    public static readonly ColorRgba[] Grounds = [new(76, 122, 69, 255), new(126, 132, 144, 255), new(232, 238, 248, 255)];

    /// <summary>Each item of <paramref name="items"/> lying on the three grounds, at the right of its cell.</summary>
    public static void DrawOnGround(SheetSurface surface, ReadOnlySpan<ItemArchetype> items, RectangleF[] cells)
    {
        Begin(surface);
        for (int i = 0; i < items.Length; i++)
        {
            for (int ground = 0; ground < Grounds.Length; ground++)
            {
                Vector2 corner = new(cells[i].X + 92f + (ground * 46f), cells[i].Y);
                Draw(surface, corner, new Vector2(44f, 44f), Grounds[ground], (ushort)items[i].Id, 1, ItemRarity.Common);
            }
        }

        End(surface);
    }

    public static void Begin(SheetSurface surface)
    {
        surface.Geometry.MinLineThickness = ArtPixel;
        surface.Geometry.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * surface.Screen);
    }

    public static void End(SheetSurface surface)
    {
        surface.Geometry.End();
        surface.Geometry.MinLineThickness = 0f;
    }

    /// <summary>A patch of ground at <paramref name="corner"/> (screen pixels) with a lying drop in its middle.</summary>
    public static void Draw(
        SheetSurface surface, Vector2 corner, Vector2 size, ColorRgba ground, ushort item, int count, ItemRarity rarity,
        byte level = 0, bool plain = false, LootCurrency currency = LootCurrency.None)
    {
        surface.Geometry.FillRectangle(new RectangleF(corner.X / Zoom, corner.Y / Zoom, size.X / Zoom, size.Y / Zoom), ground);
        Vector2 at = (corner + (size * 0.5f)) / Zoom;
        RemoteEntityView drop = new(1UL, EntityKind.LootDrop, string.Empty, at, Vector2.Zero, 6f, 0f, 0f, ArchetypeId: item, LootCount: count)
        {
            LootCurrency = currency,
            WeaponUpgradeLevel = level,
        };
        // A moment at which this drop does not sparkle.
        LootLook look = new(rarity, LootPose.Lying, 1f, Plain: plain);
        LootDropRenderer.DrawGround(surface.Geometry, in drop, in look);
        LootDropRenderer.Draw(surface.Geometry, surface.Art, in drop, in look);
    }
}
