// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Composition;
using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.App.Rendering.World.Actors.Poses;
using Carbon.App.Rendering.World.Terrain;
using Carbon.App.VectorArt.Animation.Poses;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Environment;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// The gloam stalker (ADR-231): on the ground of each region beside the hero, in the dark with its eyes and lit when struck
/// (<c>gloam_stalker.bmp</c>), and its clips before any light (<c>gloam_stalker_poses.bmp</c>).
/// </summary>
internal sealed class GloamStalkerSheet : IShowcaseSheet
{
    private const ushort Archetype = 155;
    private const float TileSize = 32f;
    private const float Zoom = 3f;
    private const float PoseZoom = 2.4f;
    private const float LanternRadius = 150f;
    private const float PoseRow = 118f;
    private const int PoseColumns = 8;

    private static readonly (string Name, BiomeKind Region)[] s_regions =
    [
        ("GLOWCAP FOREST", BiomeKind.GlowcapForest),
        ("SUNLESS SHORE", BiomeKind.SunlessShore),
        ("CRYSTAL FOREST", BiomeKind.CrystalForest),
        ("SEA OF FIRE", BiomeKind.SeaOfFire),
    ];

    public void Draw(SheetSurface surface)
    {
        if (!surface.Art.TryGetMonster(Archetype, out CompiledVectorRig? rig))
        {
            return;
        }

        this.DrawRegions(surface, rig);
        this.DrawPoses(surface, rig);
    }

    private void DrawRegions(SheetSurface surface, CompiledVectorRig rig)
    {
        UnderworldWorldGenerator generator = new(1337UL, 0.0008f, TileSize);
        ChunkWorld2D below = new(generator, tileSize: TileSize);
        using ChunkTerrainRenderer terrain = new(surface.Device, surface.Art);
        using Texture2D glows = WorldLightingPass.CreateGlowTexture(surface.Device);
        HeroFigures hero = new(surface);
        surface.Clear(new Vector4(0f, 0f, 0f, 1f));
        int panelWidth = surface.Width / 2;
        int panelHeight = surface.Height / s_regions.Length;
        Vector2 size = new Vector2(panelWidth - 4, panelHeight - 4) / Zoom;
        for (int row = 0; row < s_regions.Length; row++)
        {
            Vector2 corner = UnderworldBeastsSheet.OpenGround(generator, below, s_regions[row].Region, size);
            for (int col = 0; col < 2; col++)
            {
                bool struck = col == 1;
                surface.Device.SetViewport((col * panelWidth) + 2, surface.Height - ((row + 1) * panelHeight) + 2, (uint)(panelWidth - 4), (uint)(panelHeight - 4));
                RectangleF view = new(corner.X, corner.Y, size.X, size.Y);
                UndergroundSheet.Render(terrain, below, in view);
                Matrix4x4 projection = Matrix4x4.CreateOrthographicOffCenter(view.X, view.X + view.Width, view.Y + view.Height, view.Y, -1f, 1f);
                Vector2 heroFoot = corner + new Vector2(size.X * 0.18f, size.Y * 0.8f);
                Vector2 foot = corner + new Vector2(size.X * (struck ? 0.5f : 0.82f), size.Y * 0.8f);

                surface.Geometry.MinLineThickness = HeroFigures.ArtPixel;
                surface.Geometry.Begin(projection);
                hero.Draw(hero.Look(0, 1, 1), heroFoot, Direction8.East, default);
                VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, foot, Direction8.West, "idle", 0.4f, isNormalized: false, overlays: RigOverlay.HostileEyes);
                surface.Geometry.End();

                Light(surface, glows, projection, in view, s_regions[row].Region, heroFoot - new Vector2(0f, 20f));

                // What is painted after the lighting: the eyes, and for a moment after a blow the whole of it.
                surface.Geometry.Begin(projection);
                if (struck)
                {
                    VectorRigRenderer.DrawEntityRig(
                        surface.Geometry, rig, foot, Direction8.West, "idle", 0.4f, isNormalized: false,
                        overlays: RigOverlay.Struck | RigOverlay.HostileEyes, opacity: 0.9f);
                }
                else
                {
                    VectorRigRenderer.DrawEyes(surface.Geometry, rig, foot, Direction8.West, "idle", 0.4f, isNormalized: false);
                }

                surface.Geometry.End();
                surface.Geometry.MinLineThickness = 0f;
            }
        }

        surface.Device.SetViewport(0, 0, (uint)surface.Width, (uint)surface.Height);
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int row = 0; row < s_regions.Length; row++)
        {
            surface.Label($"{s_regions[row].Name}: IN THE DARK", new Vector2(8f, (row * panelHeight) + 6f), SheetColours.Gold, 0.7f);
            surface.Label("JUST STRUCK", new Vector2(panelWidth + 8f, (row * panelHeight) + 6f), SheetColours.Cyan, 0.7f);
        }

        surface.Sprites.End();
        surface.Save("gloam_stalker.bmp");
    }

    // The dark of the region and the hero's lantern, as the Low preset adds them.
    private static void Light(
        SheetSurface surface, Texture2D glows, Matrix4x4 projection, in RectangleF view, BiomeKind region, Vector2 lantern)
    {
        Vector3 ambient = SkyLightRule.For(new SkyConditions(
            WorldKind.Dungeon, 12f, MoonPhase.FullMoon, NightEventKind.None, NightEventPhase.None, 0f, false, 0f, false,
            Region: region)).Ambient;
        ViewBounds bounds = new(view.X, view.Y, view.X + view.Width, view.Y + view.Height);
        surface.Geometry.Begin(projection, AmbientWash.Multiply);
        AmbientWash.Draw(surface.Geometry, ambient, in bounds);
        surface.Geometry.End();

        List<PointLight> lights = [new PointLight(lantern, LanternRadius, new ColorRgba(255, 214, 150), 0.75f)];
        surface.Sprites.Begin(DepthSortMode.Immediate, BlendState.Additive, transformMatrix: projection);
        LampQuads.Draw(surface.Sprites, glows, lights, 1f);
        surface.Sprites.End();
    }

    private void DrawPoses(SheetSurface surface, CompiledVectorRig rig)
    {
        (string Label, string Clip, Direction8 Facing)[] rows =
        [
            ("stand", "idle", Direction8.West),
            ("walk", "walk", Direction8.West),
            ("rise and leap", "attack_leap", Direction8.West),
            ("flee", "run", Direction8.West),
            ("death", "idle", Direction8.West),
            ("south: walk, rise, leap", "attack_leap", Direction8.South),
        ];
        surface.Clear(new ColorRgba(112, 108, 118));
        HeroFigures hero = new(surface);
        float rowHeight = surface.Height / (float)rows.Length;
        float cell = (surface.Width - 90f) / PoseColumns;
        MonsterDeathTimeline timeline = MonsterDeathTimeline.For(MonsterRank.Normal, false);
        float[] deathAges = [0f, 0.08f, 0.11f, 0.14f, 0.17f, 0.2f, 0.23f, 0.7f];
        float[] leapShares = [0f, 0.14f, 0.34f, 0.5f, 0.6f, 0.68f, 0.8f, 0.95f];

        surface.Geometry.MinLineThickness = HeroFigures.ArtPixel;
        surface.Geometry.Begin(Matrix4x4.CreateScale(PoseZoom, PoseZoom, 1f) * surface.Screen);
        for (int row = 0; row < rows.Length; row++)
        {
            float footY = ((row + 1) * rowHeight) - 10f;
            hero.Draw(hero.Look(0, 1, 1), new Vector2(40f, footY) / PoseZoom, Direction8.East, default);
            for (int col = 0; col < PoseColumns; col++)
            {
                Vector2 foot = new Vector2(90f + ((col + 0.5f) * cell), footY) / PoseZoom;
                (string label, string clip, Direction8 facing) = rows[row];
                if (label == "death")
                {
                    MonsterDeathFrame frame = MonsterDeathPose.Sample(deathAges[col], rig.DeathStyle, in timeline, reduceMotion: false);
                    if (frame.Opacity > 0f)
                    {
                        DyingMonsterPresenter.DrawBody(surface.Geometry, rig, surface.Art, foot, -Vector2.UnitX, Vector2.UnitX,
                            rig.WorldHeight, new FallenPose("idle", 0.3f, false), in frame, RigOverlay.Fallen);
                    }

                    continue;
                }

                bool normalized = clip == "attack_leap";
                float time = leapShares[col];
                if (!normalized && rig.TryGetAnimation(clip, out CompiledVectorAnimation? animation))
                {
                    time = col * animation.Duration / PoseColumns;
                }

                if (facing == Direction8.South && col < 3)
                {
                    (clip, time, normalized) = ("walk", col * 0.4f, false);
                }

                VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, foot, facing, clip, time, normalized, overlays: RigOverlay.HostileEyes);
            }
        }

        surface.Geometry.End();
        surface.Geometry.MinLineThickness = 0f;
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int row = 0; row < rows.Length; row++)
        {
            surface.Label(rows[row].Label, new Vector2(8f, (row * rowHeight) + 4f), SheetColours.Gold, 0.7f);
        }

        surface.Sprites.End();
        surface.Save("gloam_stalker_poses.bmp");
    }
}
