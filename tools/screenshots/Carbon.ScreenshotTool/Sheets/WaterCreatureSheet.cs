// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary><c>water_creatures.bmp</c>: the water creatures from the shore to the abyss (ADR-032 D14), idle and attacking.</summary>
internal sealed class WaterCreatureSheet : IShowcaseSheet
{
    private static readonly (ushort ArchetypeId, string AttackClip, string Name, string Habitat)[] s_lineup =
    [
        (WorldActorCatalog.ShoreCrab, "attack", "Shore Crab", "Shore - Medium"),
        (WorldActorCatalog.PiranhaSlime, "attack_leap", "Piranha Slime", "Shallow - Deep"),
        (WorldActorCatalog.DriftJelly, "attack_spell", "Drift Jelly", "Medium - Deep"),
        (WorldActorCatalog.AbyssEel, "attack_leap", "Abyss Eel", "Deep - Abyss"),
        (WorldActorCatalog.AbyssLeviathan, "attack_spell", "Abyss Leviathan", "Boss - Abyss lair"),
    ];

    public void Draw(SheetSurface surface)
    {
        surface.Clear(new Vector4(0.03f, 0.12f, 0.18f, 1.0f));
        surface.Geometry.Begin(surface.Screen);
        float step = surface.Width / (float)(s_lineup.Length + 1);
        for (int i = 0; i < s_lineup.Length; i++)
        {
            (ushort archId, string atkClip, _, _) = s_lineup[i];
            if (!surface.Art.TryGetMonster(archId, out CompiledVectorRig? rig))
            {
                continue;
            }

            float cx = step * (i + 1);
            surface.Geometry.FillCircle(new Vector2(cx, 258f), 40f, new ColorRgba(14, 64, 84, 230), 20);
            VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, new Vector2(cx, 258f), Direction8.South, "idle", 0.25f, isNormalized: false,
                targetHeightOverride: 120f);
            surface.Geometry.FillCircle(new Vector2(cx, 540f), 40f, new ColorRgba(10, 40, 66, 230), 20);
            VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, new Vector2(cx, 540f), Direction8.East, atkClip, 0.5f, isNormalized: true,
                targetHeightOverride: 120f);
        }

        surface.Geometry.End();

        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        ColorRgba cyan = new(103, 232, 249, 255);
        surface.Label("CARBON WATER CREATURES", new Vector2(28f, 24f), cyan, 1.4f);
        surface.Label("TOP ROW: IDLE   |   BOTTOM ROW: ATTACK", new Vector2(28f, 52f), SheetColours.White, 1.0f);
        for (int i = 0; i < s_lineup.Length; i++)
        {
            (_, string atkClip, string name, string habitat) = s_lineup[i];
            float cx = step * (i + 1);
            surface.Label(name, new Vector2(cx - 52f, 306f), SheetColours.White, 1.0f);
            surface.Label(habitat, new Vector2(cx - 52f, 328f), cyan, 0.85f);
            surface.Label($"Clip: {atkClip}", new Vector2(cx - 48f, 592f), SheetColours.Cyan, 0.9f);
        }

        surface.Sprites.End();
        surface.Save("water_creatures.bmp");
    }
}
