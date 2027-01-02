// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Camera;
using Carbon.Graphics.OpenGL.States;
using Carbon.Contracts.Maps.Environment;
using Carbon.Maps.Biomes;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Contracts.Common.Worlds;
using Carbon.App.Rendering.PostProcessing;
using Carbon.App.Rendering.Composition;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Atmospherics.Biomes;
using Carbon.App.Rendering.Atmospherics;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Effects;
using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.App.Rendering.World.Actors.Poses;
using Carbon.App.Rendering.World.Terrain;
using Carbon.App.VectorArt.Animation.Poses;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// The keeper of the Root Fire beside the hero at its lair under the ground (<c>keeper_attacks_N.bmp</c> and
/// <c>keeper_death.bmp</c>): each of its blows as the server announces it, then its fall. <c>keeper_dark.bmp</c> is the blows
/// about to land as the game lights them with no torch near: by the hero's own lantern alone; <c>keeper_dark_low.bmp</c> is
/// the same on the Low preset, which has no light map.
/// </summary>
internal sealed class KeeperFilmstrip : IShowcaseSheet
{
    private const float TileSize = 32f;
    private const float Zoom = 1.25f;
    private const float RowHeight = 232f;
    private const float Top = 30f;
    private const int RowsPerPage = 3;

    // WorldLightingPass's shares for a place under the ground without a light map.
    private const float UnveiledShare = 0.6f;
    private const float UnmappedLift = 1.6f;

    private static readonly (string Label, AttackPhase Phase, float Progress, float Seconds)[] s_moments =
    [
        ("RAISED", AttackPhase.Windup, 0.2f, 0f),
        ("ABOUT TO LAND", AttackPhase.Windup, 0.92f, 0f),
        ("STRIKE", AttackPhase.Active, 0.25f, 0.08f),
        ("RECOVERY", AttackPhase.Recovery, 0.4f, 0.6f),
        ("AFTER", AttackPhase.None, 0f, 2.5f),
    ];

    private static readonly float[] s_deathAges = [0f, 0.95f, 1.1f, 1.25f, 1.6f, 2.4f];

    public void Draw(SheetSurface surface)
    {
        MonsterCatalog catalog = MonsterCompiler.LoadFromJson(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "resources", "config", "monsters.json")));
        MonsterDefinition keeper = catalog.Definitions.ToArray().Single(static m => m.ArchetypeId == RootFireKeeper.ArchetypeId);
        if (!surface.Art.TryGetMonster(RootFireKeeper.ArchetypeId, out CompiledVectorRig? rig) || surface.Art.DefaultCharacterRig is not { } hero)
        {
            return;
        }

        UnderworldWorldGenerator generator = new(1337UL);
        ChunkWorld2D world = new(generator, tileSize: TileSize);
        Vector2 lair = Lair(generator);
        using ChunkTerrainRenderer terrain = new(surface.Device, surface.Art);
        Stage stage = new(surface, terrain, world, lair, catalog, rig, hero);

        (string Name, int Attack, RigOverlay Overlay)[] rows =
        [
            ("SWEEP", 0, RigOverlay.None),
            ("SLAM", 1, RigOverlay.None),
            ("RING OF FIRE", 2, RigOverlay.None),
            ("WIDER FIRE (SECOND PHASE)", 3, RigOverlay.BossPhaseTwo),
            ("RAGE SLAM", 4, RigOverlay.Rage),
        ];
        int pages = (rows.Length + RowsPerPage - 1) / RowsPerPage;
        for (int page = 0; page < pages; page++)
        {
            surface.Clear(SheetColours.Black);
            int count = Math.Min(RowsPerPage, rows.Length - (page * RowsPerPage));
            for (int row = 0; row < count; row++)
            {
                (string name, int attack, RigOverlay overlay) = rows[(page * RowsPerPage) + row];
                stage.Blows(row, keeper.Attacks[attack], overlay);
                Label(surface, name, row, [.. s_moments.Select(static m => m.Label)]);
            }

            surface.Save($"keeper_attacks_{page + 1}.bmp");
        }

        surface.Clear(SheetColours.Black);
        stage.Death(0);
        Label(surface, "FALL", 0, [.. s_deathAges.Select(static a => string.Create(CultureInfo.InvariantCulture, $"{a:0.00} S"))]);
        surface.Save("keeper_death.bmp");

        (string, AttackProfileDefinition, RigOverlay)[] blows = [.. rows.Select(r => (r.Name, keeper.Attacks[r.Attack], r.Overlay))];
        Dark(surface, generator, stage, blows, GraphicsQuality.High, "keeper_dark.bmp");
        Dark(surface, generator, stage, blows, GraphicsQuality.Low, "keeper_dark_low.bmp");
    }

    // The blows through the game's own light pass: the dark of the deep region, and the lantern an empty-handed hero has.
    private static void Dark(
        SheetSurface surface, UnderworldWorldGenerator generator, Stage stage,
        (string Name, AttackProfileDefinition Blow, RigOverlay Overlay)[] blows,
        GraphicsQuality quality, string file)
    {
        const int columns = 3;
        const float cellHeight = 330f;
        PostPassPlan plan = PostPassPlan.For(quality);
        BiomeKind region = generator.SampleTile((int)(stage.Lair.X / TileSize), (int)(stage.Lair.Y / TileSize)).Biome;
        BiomeMoodField field = new();
        field.Observe(region);
        BiomeMood mood = field.Current(12f, 1f);
        SkyLight sky = SkyLightRule.For(new SkyConditions(
            WorldKind.Dungeon, 12f, MoonPhase.FullMoon, NightEventKind.None, NightEventPhase.None, 0f, false, 0f, false, Region: region));
        Vector3 ambient = sky.Ambient * mood.AmbientTint;

        using WorldPostPipeline post = new(surface.Device);
        using Texture2D glows = WorldLightingPass.CreateGlowTexture(surface.Device);
        List<PointLight> lights = new(blows.Length * 3);
        Vector4 clear = new(0f, 0f, 0f, 1f);
        if (plan.UsesOffscreenScene)
        {
            post.BeginScene(in plan, surface.Width, surface.Height, 1, in clear);
        }
        else
        {
            surface.Clear(clear);
        }

        for (int i = 0; i < blows.Length; i++)
        {
            Cell cell = new(
                i % columns * (surface.Width / columns), 24 + (i / columns * (int)cellHeight),
                (surface.Width / columns) - 4, (int)cellHeight - 28);
            GeometryBatch batch = stage.Begin(cell, out RectangleF view);
            (Vector2 heroFoot, Vector2 foot, AttackPhaseView attack) =
                stage.Blow(batch, blows[i].Blow, blows[i].Overlay, AttackPhase.Windup, 0.92f, 0f, 2);
            batch.End();
            int first = lights.Count;
            KeeperFireLight.Add(lights, foot, in attack, plan.UsesLightMap);
            for (int at = first; at < lights.Count; at++)
            {
                Vector2 panel = new(cell.X, cell.Y);
                lights[at] = lights[at] with
                {
                    Position = panel + ((lights[at].Position - new Vector2(view.X, view.Y)) * Zoom),
                    Radius = lights[at].Radius * Zoom,
                };
            }

            Vector2 held = heroFoot + new Vector2(0f, -14f) - new Vector2(view.X, view.Y);
            lights.Add(new PointLight(new Vector2(cell.X, cell.Y) + (held * Zoom), 130f * Zoom, new ColorRgba(255, 206, 150), plan.UsesLightMap ? 0.6f : 0.6f * UnveiledShare));
        }

        surface.Device.SetViewport(0, 0, (uint)surface.Width, (uint)surface.Height);
        if (plan.UsesLightMap)
        {
            post.BeginLightMap(ambient);
            surface.Sprites.Begin(DepthSortMode.Immediate, BlendState.Additive, transformMatrix: surface.Screen);
            LampQuads.DrawLightMap(surface.Sprites, glows, lights, sky.Night);
            surface.Sprites.End();
            post.Composite(
                in plan, mood.Apply(TimeOfDayGrading.For(underground: true, 12f, 0f, 1f, 0f, 0f)), ambient,
                surface.Width, surface.Height, 1);
        }
        else
        {
            // As WorldLightingPass does without a light map: the dark is multiplied on, lifted under the ground, and the
            // lamps are added straight onto the picture.
            surface.Geometry.Begin(surface.Screen, AmbientWash.Multiply);
            ViewBounds all = new(0f, 0f, surface.Width, surface.Height);
            AmbientWash.Draw(surface.Geometry, ambient * UnmappedLift, in all);
            surface.Geometry.End();
            surface.Sprites.Begin(DepthSortMode.Immediate, BlendState.Additive, transformMatrix: surface.Screen);
            LampQuads.Draw(surface.Sprites, glows, lights, sky.Night);
            surface.Sprites.End();
        }

        // The lamps reach past their panels; the page between them stays black.
        surface.Geometry.Begin(surface.Screen);
        for (int i = blows.Length; i < columns * 2; i++)
        {
            surface.Geometry.FillRectangle(
                new RectangleF(i % columns * (surface.Width / columns), 0f + (i / columns * cellHeight), surface.Width / columns, cellHeight),
                SheetColours.Black);
        }

        surface.Geometry.FillRectangle(new RectangleF(0f, 2 * cellHeight, surface.Width, surface.Height - (2 * cellHeight)), SheetColours.Black);
        surface.Geometry.End();

        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int i = 0; i < blows.Length; i++)
        {
            Vector2 at = new((i % columns * (surface.Width / columns)) + 8f, 8f + (i / columns * cellHeight));
            surface.Label(blows[i].Name, at, SheetColours.Gold, 0.75f);
        }

        surface.Sprites.End();
        surface.Save(file);
    }

    private static void Label(SheetSurface surface, string name, int row, string[] columns)
    {
        surface.Device.SetViewport(0, 0, (uint)surface.Width, (uint)surface.Height);
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        float y = Top + (row * RowHeight);
        surface.Label(name, new Vector2(10f, y - 18f), SheetColours.Gold, 0.85f);
        for (int col = 0; col < columns.Length; col++)
        {
            surface.Label(columns[col], new Vector2((col * surface.Width / (float)columns.Length) + 8f, y + 4f), SheetColours.White, 0.65f);
        }

        surface.Sprites.End();
    }

    private static Vector2 Lair(UnderworldWorldGenerator generator)
    {
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                if (generator.Lairs.TryGet(x, y, out (int TileX, int TileY) tile))
                {
                    return new Vector2(tile.TileX + 0.5f, tile.TileY + 0.5f) * TileSize;
                }
            }
        }

        throw new InvalidOperationException("No lair near the start of the underworld.");
    }

    private sealed record Stage(
        SheetSurface Surface, ChunkTerrainRenderer Terrain, ChunkWorld2D World, Vector2 Lair, MonsterCatalog Catalog,
        CompiledVectorRig Keeper, CompiledVectorRig Hero)
    {
        public void Blows(int row, AttackProfileDefinition blow, RigOverlay overlay)
        {
            for (int col = 0; col < s_moments.Length; col++)
            {
                (_, AttackPhase phase, float progress, float struck) = s_moments[col];
                GeometryBatch batch = this.Begin(row, col, s_moments.Length);
                _ = this.Blow(batch, blow, overlay, phase, progress, struck, col);
                batch.End();
            }
        }

        /// <summary>One moment of a blow on an open batch; returns who stands where and what was announced.</summary>
        public (Vector2 Hero, Vector2 Keeper, AttackPhaseView Attack) Blow(
            GeometryBatch batch, AttackProfileDefinition blow, RigOverlay overlay, AttackPhase phase, float progress, float struck, int col)
        {
            AttackProfile profile = this.Profile(blow);
            AttackPhaseChangedEvent said = AnnouncedBlow.Of(in profile);
            float reach = said.AreaRadius;
            Vector2 foot = this.Lair - new Vector2(44f, 0f);
            Vector2 heroFoot = this.Lair + new Vector2(52f, 6f);
            Vector2 target = said.Kind == AttackKind.Spell ? heroFoot : foot + new Vector2(reach * 0.5f, 0f);
            AttackPhaseView view = new(
                said.Kind, phase, progress, target, Vector2.UnitX, reach, said.HalfAngleRadians, said.Shape, blow.VisualVfxId,
                PhaseSeconds: 0.6f, StrikeSeconds: phase is AttackPhase.Windup ? null : struck);
            if (blow.LingerTicks > 0 && phase != AttackPhase.Windup)
            {
                BurningGroundMarks marks = new();
                marks.Update([Seen(foot, view)], this.Catalog, 0f);
                marks.Draw(batch, col * 0.37f, reduceMotion: false);
            }

            if (phase != AttackPhase.None)
            {
                AttackTelegraphRenderer.Draw(batch, foot, view, 0.2f + (col * 0.37f));
                StrikeBurstRenderer.DrawGround(batch, foot, view, reduceMotion: false, RootFireKeeper.ArchetypeId);
            }

            Shadow(batch, foot, 24f);
            Shadow(batch, heroFoot, 10f);
            VectorRigRenderer.DrawEntityRig(batch, this.Hero, heroFoot, Direction8.West, "idle", 0.2f, isNormalized: true);
            if (phase == AttackPhase.None)
            {
                VectorRigRenderer.DrawEntityRig(batch, this.Keeper, foot, Direction8.East, "idle", 0.3f, isNormalized: true, overlays: overlay);
            }
            else
            {
                string clip = MonsterAttackAnimator.ResolveClip(this.Keeper, view.Way);
                AttackPhaseMarks phaseMarks = this.Keeper.TryGetAnimation(clip, out CompiledVectorAnimation? animation)
                    ? animation.PhaseMarks
                    : AttackPhaseMarks.Default;
                VectorRigRenderer.DrawEntityRig(batch, this.Keeper, foot, Direction8.East, clip,
                    MonsterAttackAnimator.ToClipTime(phase, progress, in phaseMarks), isNormalized: true, overlays: overlay);
                StrikeBurstRenderer.DrawHands(batch, foot, this.Keeper.WorldHeight, view, drawsBow: false, reduceMotion: false);
            }

            return (heroFoot, foot, view);
        }

        public void Death(int row)
        {
            MonsterDeathTimeline timeline = MonsterDeathTimeline.For(MonsterRank.Boss, false);
            for (int col = 0; col < s_deathAges.Length; col++)
            {
                GeometryBatch batch = this.Begin(row, col, s_deathAges.Length);
                Vector2 foot = this.Lair - new Vector2(30f, 0f);
                Vector2 heroFoot = this.Lair + new Vector2(52f, 6f);
                MonsterDeathFrame frame = MonsterDeathPose.Sample(s_deathAges[col], this.Keeper.DeathStyle, in timeline, false);
                Shadow(batch, heroFoot, 10f);
                VectorRigRenderer.DrawEntityRig(batch, this.Hero, heroFoot, Direction8.West, "idle", 0.2f, isNormalized: true);
                if (frame.Opacity > 0f)
                {
                    DyingMonsterPresenter.DrawBody(batch, this.Keeper, this.Surface.Art, foot, Vector2.UnitX, Vector2.UnitX,
                        this.Keeper.WorldHeight, new FallenPose("idle", 0.3f, false), in frame,
                        KeeperFall.Look(
                            s_deathAges[col] < timeline.LandSeconds ? RigOverlay.Rage | RigOverlay.HostileEyes : RigOverlay.Still,
                            landed: s_deathAges[col] >= timeline.LandSeconds));
                }

                KeeperFall.DrawEmber(batch, foot, this.Keeper.WorldHeight, s_deathAges[col] - timeline.LandSeconds);

                batch.End();
            }
        }

        private static void Shadow(GeometryBatch batch, Vector2 at, float radius) =>
            batch.FillCircle(at, radius, new ColorRgba(0, 0, 0, 110), 16);

        private static RemoteEntityView Seen(Vector2 foot, in AttackPhaseView view) =>
            new(1UL, EntityKind.Monster, "keeper", foot, Vector2.Zero, 28f, 1f, 1f, RootFireKeeper.ArchetypeId) { Attack = view };

        private AttackProfile Profile(AttackProfileDefinition blow)
        {
            ushort index = this.Catalog.GetIndex("root_fire_keeper");
            this.Catalog.GetAttackProfileRange(index, out ushort first, out _);
            int at = 0;
            while (!ReferenceEquals(this.Catalog.GetDefinition(index).Attacks[at], blow))
            {
                at++;
            }

            return this.Catalog.AttackProfiles[first + at];
        }

        // The ground of one cell, then the batch open in world units over it.
        private GeometryBatch Begin(int row, int col, int columns)
        {
            int width = this.Surface.Width / columns;
            return this.Begin(new Cell(col * width, (int)(Top + (row * RowHeight)) + 20, width - 4, (int)RowHeight - 44), out _);
        }

        public GeometryBatch Begin(Cell cell, out RectangleF view)
        {
            this.Surface.Device.SetViewport(cell.X, this.Surface.Height - cell.Y - cell.Height, (uint)cell.Width, (uint)cell.Height);
            Vector2 size = new Vector2(cell.Width, cell.Height) / Zoom;
            view = new RectangleF(this.Lair.X - (size.X * 0.5f), this.Lair.Y - (size.Y * 0.74f), size.X, size.Y);
            UndergroundSheet.Render(this.Terrain, this.World, in view);
            GeometryBatch batch = this.Surface.Geometry;
            batch.Begin(Matrix4x4.CreateOrthographicOffCenter(view.X, view.X + view.Width, view.Y + view.Height, view.Y, -1f, 1f));
            return batch;
        }
    }

    // A panel of a page, in screen pixels from the top left.
    private readonly record struct Cell(int X, int Y, int Width, int Height);
}
