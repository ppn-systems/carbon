// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Enchanting;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// <c>gear_effects_held_0..2.bmp</c>: the hero holding an iron sword at several forge levels and enchant auras, drawn at one
/// world unit per pixel, as the pixel-art world target does.
/// </summary>
internal sealed class HeldGearSheet : IShowcaseSheet
{
    private const float HeldCell = 60f;
    private static readonly RectangleF s_region = new(0f, 0f, 660f, 120f);

    public void Draw(SheetSurface surface)
    {
        for (int frame = 0; frame < 3; frame++)
        {
            surface.Clear(SheetColours.Page);
            surface.Geometry.Begin(surface.Screen);
            DrawHeld(surface, GearSamples.StillTime + (frame * 0.45f));
            surface.Geometry.End();
            surface.Save($"gear_effects_held_{frame}.bmp");
        }
    }

    private static void DrawHeld(SheetSurface surface, float time)
    {
        GeometryBatch geom = surface.Geometry;
        if (surface.Art.DefaultCharacterRig is not { } rig)
        {
            return;
        }

        uint sword = surface.Items.ItemCatalog.ResolveId("iron_sword");
        uint head = surface.Items.ItemCatalog.ResolveId("iron_helmet");
        uint chest = surface.Items.ItemCatalog.ResolveId("iron_chestplate");
        uint legs = surface.Items.ItemCatalog.ResolveId("iron_leggings");
        uint feet = surface.Items.ItemCatalog.ResolveId("iron_boots");
        if (!surface.Art.TryGetItem(sword, out CompiledItemVectorArt? swordArt))
        {
            return;
        }

        // As in pixel mode: one low-resolution pixel is the minimum stroke, and the effects run at medium quality.
        geom.MinLineThickness = 1f;
        geom.FillRectangle(s_region, new ColorRgba(58, 92, 60, 255));
        for (int i = 0; i < GearSamples.Held.Length; i++)
        {
            (byte level, EnchantAuraKind kind, byte lines, byte armourLevel, EnchantAuraKind armourKind, byte armourLines) = GearSamples.Held[i];
            Vector2 foot = new(s_region.X + (i * HeldCell) + (HeldCell * 0.42f), s_region.Y + 92f);
            geom.FillCircle(foot + new Vector2(1f, 1f), 7f, new ColorRgba(0, 0, 0, 70), 12);
            // An armour-lines value of 255 marks plain armour; any other armour row also wears the iron set.
            bool armoured = armourLines > 0 || armourLevel > 0;
            byte armourGlow = armourLines is > 0 and <= 4 ? new EnchantGlow(armourLines, armourKind).Pack() : (byte)0;
            ArmorVfx armour = new(armourLevel, armourGlow, armourLevel, armourGlow, armourLevel, armourGlow, armourLevel, armourGlow);
            VisualEquipmentLoadout loadout = armoured
                ? new((ushort)head, (ushort)chest, (ushort)legs, (ushort)feet, (ushort)sword, level, new EnchantGlow(lines, kind).Pack(), armour)
                : new(0, 0, 0, 0, (ushort)sword, level, new EnchantGlow(lines, kind).Pack());
            VectorRigRenderer.DrawEntityRig(
                geom,
                rig,
                foot,
                Direction8.SouthEast,
                "idle",
                0.3f,
                isNormalized: false,
                equippedItem: swordArt,
                equipment: loadout,
                art: surface.Art,
                overlayTime: time + (i * 0.37f));
        }

        geom.MinLineThickness = 0f;
    }
}
