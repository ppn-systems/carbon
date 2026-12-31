// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary><c>monsters_day_night_elite.bmp</c>: monsters by day and by night, normal and elite.</summary>
internal sealed class DayNightEliteSheet : IShowcaseSheet
{
    private const float FirstX = 90f;
    private const float Spacing = 137f;
    private const float DayFootY = 300f;
    private const float NightFootY = 620f;
    private const float Scale = 2.6f; // rigs are drawn at world height x Scale so relative sizes (elites are bigger) stay honest

    private static readonly ushort[] s_lineup =
    [
        WorldActorCatalog.WildSlime,
        WorldActorCatalog.SlimeKing,
        WorldActorCatalog.OrcShaman,
        WorldActorCatalog.OrcWarlord,
        WorldActorCatalog.FrostWolf,
        WorldActorCatalog.SkeletonArcher,
        WorldActorCatalog.RockGolem,
        WorldActorCatalog.AshWraith,
        WorldActorCatalog.CrimsonDemon,
    ];

    public void Draw(SheetSurface surface)
    {
        surface.Clear(new Vector4(0.06f, 0.07f, 0.10f, 1.0f));
        DrawRigs(surface);

        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label("MONSTERS: DAY VS NIGHT, NORMAL VS ELITE (RIG OVERLAYS, NO LIGHTS)", new Vector2(24f, 22f), SheetColours.Gold, 1.2f);
        surface.Label("DAY", new Vector2(28f, 80f), SheetColours.White, 1.1f);
        surface.Label("NIGHT: EYE GLOW + AURA", new Vector2(28f, 400f), SheetColours.White, 1.1f);
        for (int i = 0; i < s_lineup.Length; i++)
        {
            if (!surface.Art.TryGetMonster(s_lineup[i], out CompiledVectorRig? rig))
            {
                continue;
            }

            float cx = FirstX + (i * Spacing);
            surface.Label(rig.Title, new Vector2(cx - 50f, DayFootY + 12f), SheetColours.White, 0.8f);
            surface.Label(rig.Title, new Vector2(cx - 50f, NightFootY + 12f), SheetColours.White, 0.8f);
            if (rig.IsElite)
            {
                surface.Label("ELITE", new Vector2(cx - 18f, DayFootY + 30f), SheetColours.Gold, 0.8f);
                surface.Label("ELITE", new Vector2(cx - 18f, NightFootY + 30f), SheetColours.Gold, 0.8f);
            }
        }

        surface.Sprites.End();
        surface.Save("monsters_day_night_elite.bmp");
    }

    private static void DrawRigs(SheetSurface surface)
    {
        surface.Geometry.Begin(surface.Screen);
        surface.Geometry.FillRectangle(new RectangleF(16f, 70f, surface.Width - 32f, 268f), new ColorRgba(92, 128, 92, 255));
        surface.Geometry.FillRectangle(new RectangleF(16f, 390f, surface.Width - 32f, 268f), new ColorRgba(16, 22, 46, 255));
        for (int i = 0; i < s_lineup.Length; i++)
        {
            if (!surface.Art.TryGetMonster(s_lineup[i], out CompiledVectorRig? rig))
            {
                continue;
            }

            float cx = FirstX + (i * Spacing);
            RigOverlay elite = rig.IsElite ? RigOverlay.EliteCrown : RigOverlay.None;
            float height = rig.WorldHeight * Scale;

            surface.Geometry.FillCircle(new Vector2(cx, DayFootY), 20f, new ColorRgba(0, 0, 0, 70), 16);
            VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, new Vector2(cx, DayFootY), Direction8.South, "idle", 0.2f, isNormalized: false,
                targetHeightOverride: height, overlays: elite, overlayTime: 0.4f + i);

            surface.Geometry.FillCircle(new Vector2(cx, NightFootY), 20f, new ColorRgba(0, 0, 0, 110), 16);
            VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, new Vector2(cx, NightFootY), Direction8.South, "idle", 0.2f, isNormalized: false,
                targetHeightOverride: height, overlays: elite | RigOverlay.NightGlow, overlayTime: 0.4f + i);
        }

        surface.Geometry.End();
    }
}
