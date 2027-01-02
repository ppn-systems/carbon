// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.World.Actors.Poses;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Composition;
using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.App.Rendering.World.Terrain;
using Carbon.App.Rendering.World.Underground;
using Carbon.App.VectorArt.Animation.Poses;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Environment;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// The two beasts of the lava in a lake, sunk and lit by the code the client draws them with and under the dark of the
/// underworld (<c>underworld_lava_beasts.bmp</c>): lying hidden, coming up, gliding, the slam, climbing out, and death.
/// </summary>
internal sealed class LavaBeastsSheet : IShowcaseSheet
{
    private const float TileSize = 32f;
    private const float Deep = 7f * TileSize;
    private const ushort Tortoise = 152;
    private const ushort Hound = 153;
    private const ushort Hero = 0;

    private static readonly WaterFeel s_feel = new(false, false, false);

    // Where from the shore each stands, what it does then, and how long that has gone on.
    private static readonly Panel[] s_panels =
    [
        new("lying hidden", Tortoise, Deep, Act.Hidden, 2.2f),
        new("coming up", Tortoise, Deep, Act.Emerge, 0.6f),
        new("slam: it rears up", Tortoise, Deep, Act.Windup, 0.85f),
        new("slam: it falls back", Tortoise, Deep, Act.Strike, 0.1f),
        new("gliding 1", Tortoise, Deep + 24f, Act.Glide, 0f),
        new("gliding 2", Tortoise, Deep + 12f, Act.Glide, 0.4f),
        new("gliding 3", Tortoise, Deep, Act.Glide, 0.8f),
        new("gliding 4", Tortoise, Deep - 12f, Act.Glide, 1.2f),
        new("climbing out 1", Tortoise, 44f, Act.Glide, 0.2f),
        new("climbing out 2", Tortoise, 10f, Act.Glide, 0.2f),
        new("ashore it walks", Tortoise, -34f, Act.Walk, 0.2f),
        new("death: dark, going down", Tortoise, Deep, Act.Death, 0.3f),
        new("kiln hound swims", Hound, Deep, Act.Glide, 0.3f),
        new("kiln hound climbing out", Hound, 10f, Act.Glide, 0.2f),
        new("kiln hound ashore", Hound, -34f, Act.Walk, 0.3f),
        new("kiln hound dying", Hound, Deep, Act.Death, 0.15f),
    ];

    private static readonly Panel[] s_close =
    [
        new("gliding", Tortoise, Deep, Act.Glide, 0.4f),
        new("the slam", Tortoise, Deep, Act.Windup, 0.85f),
    ];

    private static readonly Panel[] s_together =
    [
        new("the hero", Hero, Deep, Act.Glide, 0.4f),
        new("magma tortoise", Tortoise, Deep, Act.Glide, 0.4f),
        new("kiln hound", Hound, Deep, Act.Glide, 0.3f),
    ];

    private enum Act
    {
        Hidden,
        Emerge,
        Glide,
        Walk,
        Windup,
        Strike,
        Death,
    }

    public void Draw(SheetSurface surface)
    {
        Page(surface, s_panels, 4, 4, 2.2f, "underworld_lava_beasts.bmp");
        Page(surface, s_close, 2, 1, 6f, "underworld_lava_beasts_close.bmp");
        Page(surface, s_together, 3, 1, 5f, "underworld_lava_together.bmp");
    }

    private static void Page(SheetSurface surface, Panel[] panels, int columns, int rows, float zoom, string file)
    {
        ChunkWorld2D below = new(new UnderworldWorldGenerator(1337UL, 0.0008f, TileSize), tileSize: TileSize);
        using ChunkTerrainRenderer terrain = new(surface.Device, surface.Art);
        using Texture2D glows = WorldLightingPass.CreateGlowTexture(surface.Device);
        HeroFigures hero = new(surface);
        Vector2 shore = Shore(below);
        DeepGlows deep = new();
        int width = surface.Width / columns;
        int height = surface.Height / rows;
        surface.Clear(new Vector4(0f, 0f, 0f, 1f));
        for (int i = 0; i < panels.Length; i++)
        {
            Panel panel = panels[i];
            CompiledVectorRig? rig = null;
            if (panel.Archetype != Hero && !surface.Art.TryGetMonster(panel.Archetype, out rig))
            {
                continue;
            }

            int px = i % columns * width;
            int py = i / columns * height;
            surface.Device.SetViewport(px + 1, surface.Height - py - height + 1, (uint)(width - 2), (uint)(height - 2));
            Vector2 size = new Vector2(width - 2, height - 2) / zoom;
            Vector2 foot = shore + new Vector2(panel.FromShore, 0f);
            RectangleF view = new(foot.X - (size.X * 0.5f), foot.Y - (size.Y * 0.7f), size.X, size.Y);
            UndergroundSheet.Render(terrain, below, in view);
            Matrix4x4 projection = Matrix4x4.CreateOrthographicOffCenter(view.X, view.X + view.Width, view.Y + view.Height, view.Y, -1f, 1f);
            if (rig is null)
            {
                Alone(surface, glows, below, hero, foot, panel.At, projection, in view);
                continue;
            }

            Scene(surface, glows, deep, below, hero, rig, panel, foot, projection, in view);
        }

        surface.Device.SetViewport(0, 0, (uint)surface.Width, (uint)surface.Height);
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int i = 0; i < panels.Length; i++)
        {
            surface.Label(panels[i].Title, new Vector2((i % columns * width) + 6f, (i / columns * height) + 3f), SheetColours.White, 0.65f);
        }

        surface.Sprites.End();
        surface.Save(file);
    }

    // Dry floor with lava twelve tiles east of it: the place where the floor ends.
    private static Vector2 Shore(ChunkWorld2D world)
    {
        for (int y = -600; y < 600; y += 3)
        {
            for (int x = -600; x < 600; x++)
            {
                MapTile floor = world.Ground.PeekTile(x - 1, y);
                bool fits = floor.IsDryGround && floor.HeightLevel == 0 && world.NavGrid.IsWalkable(x - 1, y) && world.NavGrid.IsWalkable(x - 3, y);
                for (int dx = 0; dx < 12 && fits; dx++)
                {
                    for (int dy = dx < 3 ? 0 : -3; dy <= (dx < 3 ? 0 : 3) && fits; dy++)
                    {
                        MapTile tile = world.Ground.PeekTile(x + dx, y + dy);
                        fits = tile.IsLava;
                    }
                }

                if (fits)
                {
                    return TileSpace.Middle(x, y, TileSize) - new Vector2(TileSize * 0.5f, 0f);
                }
            }
        }

        throw new InvalidOperationException("No lake of lava near the origin.");
    }

    private static void Scene(
        SheetSurface surface, Texture2D glows, DeepGlows deep, ChunkWorld2D world, HeroFigures hero, CompiledVectorRig rig, Panel panel,
        Vector2 foot, Matrix4x4 projection, in RectangleF view)
    {
        float depth = LavaWading.DepthAt(world, foot);
        WadingRenderer.Wade wade = depth > 0f ? WadingRenderer.SwimmingMelt(depth, rig.LavaDraught, rig.WorldHeight, 14f) : default;
        Vector2 velocity = panel.Act is Act.Glide or Act.Walk ? new Vector2(-40f, 0f) : Vector2.Zero;
        AttackPhaseView attack = panel.Act is Act.Windup or Act.Strike
            ? new AttackPhaseView(
                AttackKind.Melee, panel.Act == Act.Windup ? AttackPhase.Windup : AttackPhase.Active, panel.At, foot - new Vector2(40f, 0f),
                -Vector2.UnitX, 66f, MathF.PI, AttackAreaShape.Circle)
            : default;
        RemoteEntityView beast = new(
            1UL, EntityKind.Monster, string.Empty, foot, velocity, 14f, 100f, 100f, ArchetypeId: panel.Archetype, Attack: attack,
            VisualEffects: panel.Act == Act.Hidden ? ActorVisualEffectMask.Hidden : ActorVisualEffectMask.None,
            EmergeSeconds: panel.Act == Act.Emerge ? panel.At : float.PositiveInfinity);
        wade = LavaSwim.Posed(in wade, in beast, panel.At, still: false);
        (string clip, float time, bool normalized) = panel.Act switch
        {
            Act.Hidden => ("hidden", 0.68f, true),
            Act.Emerge => ("emerge", panel.At, true),
            Act.Windup => ("attack_slam", 0.35f, true),
            Act.Strike => ("attack_slam", 0.65f, true),
            Act.Walk => ("walk", panel.At, false),
            Act.Glide or Act.Death => ("idle", panel.At, false),
            _ => ("idle", panel.At, false),
        };

        List<PointLight> lights = new(32) { new PointLight(foot - new Vector2(50f, 20f), 90f, new ColorRgba(255, 220, 170), 0.3f) };
        surface.Geometry.MinLineThickness = HeroFigures.ArtPixel;
        surface.Geometry.Begin(projection);
        deep.Draw(surface.Geometry, world, lights, in view, panel.At + 3f, reduceMotion: false, rich: false, collectLights: true);
        if (panel.Act is Act.Windup or Act.Strike)
        {
            Wader(surface, world, hero, foot - new Vector2(44f, 0f), panel.At);
        }

        bool inLava = wade.IsWading;
        if (inLava)
        {
            WadingRenderer.DrawBehind(surface.Geometry, foot, in wade, velocity, panel.At, 1U, s_feel);
        }

        if (panel.Act == Act.Death)
        {
            wade = LavaSwim.Sinking(in wade, panel.At, rig.WorldHeight);
        }

        Vector2 drawn = foot + new Vector2(0f, inLava ? wade.Sink : 0f);

        int mark = WadingRenderer.BeginBody(surface.Geometry, inLava);
        if (panel.Act == Act.Death)
        {
            MonsterDeathTimeline timeline = MonsterDeathTimeline.For(MonsterRank.Normal, false);
            MonsterDeathFrame frame = MonsterDeathPose.Sample(panel.At, rig.DeathStyle, in timeline, reduceMotion: false);
            DyingMonsterPresenter.DrawBody(surface.Geometry, rig, surface.Art, drawn, -Vector2.UnitX, Vector2.UnitX,
                rig.WorldHeight, new FallenPose("idle", 0.3f, false), in frame, RigOverlay.Fallen | RigOverlay.Still);
        }
        else
        {
            VectorRigRenderer.DrawEntityRig(
                surface.Geometry, rig, drawn, Direction8.West, LavaSwim.Clip(in wade, clip), LavaSwim.Clip(in wade, clip) == clip ? time : panel.At, normalized && LavaSwim.Clip(in wade, clip) == clip,
                overlays: panel.Act == Act.Hidden ? RigOverlay.None : RigOverlay.HostileEyes);
        }

        if (inLava)
        {
            WadingRenderer.DrawFront(surface.Geometry, mark, surface.Art, TileSize, foot, in wade, velocity, Direction8.West, panel.At, 1U, s_feel);
        }

        surface.Geometry.End();
        surface.Geometry.MinLineThickness = 0f;

        if (panel.Act is not (Act.Hidden or Act.Death))
        {
            lights.Add(new PointLight(foot - new Vector2(0f, 14f), 92f, new ColorRgba(255, 120, 40), 0.35f));
        }

        Dark(surface, glows, lights, projection, in view);
    }

    // The hero as they stand in the same lake.
    private static void Alone(
        SheetSurface surface, Texture2D glows, ChunkWorld2D world, HeroFigures hero, Vector2 foot, float time, Matrix4x4 projection,
        in RectangleF view)
    {
        surface.Geometry.MinLineThickness = HeroFigures.ArtPixel;
        surface.Geometry.Begin(projection);
        Wader(surface, world, hero, foot, time);
        surface.Geometry.End();
        surface.Geometry.MinLineThickness = 0f;
        List<PointLight> lights = new(2) { new PointLight(foot - new Vector2(30f, 20f), 90f, new ColorRgba(255, 220, 170), 0.3f) };
        Dark(surface, glows, lights, projection, in view);
    }

    private static void Dark(SheetSurface surface, Texture2D glows, List<PointLight> lights, Matrix4x4 projection, in RectangleF view)
    {
        // The game's own dark under the ground, and its lamps, as the Low preset adds them.
        Vector3 dark = SkyLightRule.For(new SkyConditions(
            WorldKind.Dungeon, 12f, MoonPhase.FullMoon, NightEventKind.None, NightEventPhase.None, 0f, false, 0f, false)).Ambient;
        ViewBounds bounds = new(view.X, view.Y, view.X + view.Width, view.Y + view.Height);
        surface.Geometry.Begin(projection, AmbientWash.Multiply);
        AmbientWash.Draw(surface.Geometry, Vector3.Min(dark * 2.8f, Vector3.One), in bounds);
        surface.Geometry.End();
        surface.Sprites.Begin(DepthSortMode.Immediate, BlendState.Additive, transformMatrix: projection);
        LampQuads.Draw(surface.Sprites, glows, lights, 0.45f);
        surface.Sprites.End();
    }

    // The one it strikes, in the lava to the waist as the client draws them.
    private static void Wader(SheetSurface surface, ChunkWorld2D world, HeroFigures hero, Vector2 foot, float time)
    {
        WadingRenderer.Wade wade = WadingRenderer.Molten(LavaWading.DepthAt(world, foot), 35f, 7f, 0);
        WadingRenderer.DrawBehind(surface.Geometry, foot, in wade, Vector2.Zero, time, 2U, s_feel);
        int mark = WadingRenderer.BeginBody(surface.Geometry, tinted: true);
        hero.Draw(hero.Look(0, 1, 1), foot + new Vector2(0f, wade.Sink), Direction8.East, default);
        WadingRenderer.DrawFront(surface.Geometry, mark, surface.Art, TileSize, foot, in wade, Vector2.Zero, Direction8.East, time, 2U, s_feel);
    }

    private readonly record struct Panel(string Title, ushort Archetype, float FromShore, Act Act, float At);
}
