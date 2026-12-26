// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Simulation.ECS.Systems;
using Carbon.Progression.Actors;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.Rendering.World.Actors;

using Carbon.ScreenshotTool.Sheets;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Filmstrips of the reactive animation states (`--showcase`): <c>anim_hurt.bmp</c> (hit recoil per rig at equal time
/// steps after a hit), <c>anim_death.bmp</c> and <c>anim_death_boss.bmp</c> (a death over its whole duration, per style and for a boss) and
/// <c>anim_jump.bmp</c> (a jump stepped through <see cref="JumpMotionTracker"/> at 120 Hz, landing squash included).
/// Each cell is composed the way the world renderer composes the live actor.
/// </summary>
internal static class AnimationStateFilmstrip
{
    private const float Zoom = 2f;
    private const float LabelWidth = 150f;
    private const float ColWidth = 140f;
    private const float FirstRowY = 64f;
    private const float RowHeight = 104f;
    private const int Columns = 8;
    private const float FrameDt = 1f / 120f;
    private const float HitWindowSeconds = 0.16f;
    private const int JumpSlots = 2; // a jump row is two rows tall so the apex stays inside its cell

    // (rig id or 0 for the hero, label, boss): rig ids are the catalog.cvg.json monster ids.
    private static readonly (ushort RigId, string Label, bool Boss)[] s_hurtRows =
    [
        (WorldActorCatalog.WildSlime, "Wild Slime", false),
        (WorldActorCatalog.FrostWolf, "Frost Wolf", false),
        (WorldActorCatalog.RockGolem, "Rock Golem", false),
        (WorldActorCatalog.AshWraith, "Ash Wraith", false),
        (LandBosses.ElderRootwarden, "Rootwarden (boss)", true),
        (0, "Hero", false),
    ];

    private static readonly (ushort RigId, string Label, bool ReduceMotion, bool Low)[] s_styleDeathRows =
    [
        (WorldActorCatalog.WildSlime, "Wild Slime\nSplat", false, false),
        (WorldActorCatalog.FrostWolf, "Frost Wolf\nCollapse", false, false),
        (WorldActorCatalog.RockGolem, "Rock Golem\nTopple", false, false),
        (WorldActorCatalog.AshWraith, "Ash Wraith\nDissolve", false, false),
        (WorldActorCatalog.FrostWolf, "Frost Wolf\nReduce Motion", true, false),
        (WorldActorCatalog.FrostWolf, "Frost Wolf\nLow", false, true),
    ];

    private static readonly (ushort RigId, string Label, bool ReduceMotion, bool Low)[] s_bossDeathRows =
    [
        (LandBosses.ElderRootwarden, "Rootwarden", false, false),
        (LandBosses.ElderRootwarden, "Rootwarden\nReduce Motion", true, false),
        (LandBosses.ElderRootwarden, "Rootwarden\nLow", false, true),
    ];

    // (rig id or 0 for the hero, facing, label).
    private static readonly (ushort RigId, Direction8 Facing, string Label)[] s_jumpRows =
    [
        (0, Direction8.East, "Hero, side"),
        (0, Direction8.South, "Hero, front"),
        (WorldActorCatalog.FrostWolf, Direction8.East, "Frost Wolf"),
    ];

    /// <summary>Renders the three pages into <paramref name="outputDir"/>.</summary>
    /// <param name="window">Showcase window.</param>
    /// <param name="geom">Geometry batch.</param>
    /// <param name="sprites">Sprite batch for labels.</param>
    /// <param name="font">Label font.</param>
    /// <param name="art">Vector art library.</param>
    /// <param name="ortho">Screen projection.</param>
    /// <param name="outputDir">Output folder.</param>
    public static void Render(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string outputDir)
    {
        RenderHurt(window, geom, sprites, font, art, ortho, System.IO.Path.Combine(outputDir, "anim_hurt.bmp"));
        RenderDeath(window, geom, sprites, font, art, ortho, System.IO.Path.Combine(outputDir, "anim_death.bmp"), boss: false);
        RenderDeath(window, geom, sprites, font, art, ortho, System.IO.Path.Combine(outputDir, "anim_death_boss.bmp"), boss: true);
        PropFallFilmstrip.Render(window, geom, sprites, font, art, ortho, System.IO.Path.Combine(outputDir, "anim_fall.bmp"));
        RenderJump(window, geom, sprites, font, art, ortho, System.IO.Path.Combine(outputDir, "anim_jump.bmp"));
        RenderTransitions(window, geom, sprites, font, art, ortho, System.IO.Path.Combine(outputDir, "anim_transitions.bmp"));
        RenderLocomotion(window, geom, sprites, font, art, ortho, System.IO.Path.Combine(outputDir, "anim_locomotion.bmp"));
        RenderWalkCycles(window, geom, sprites, font, art, ortho, outputDir);
        RenderSecondary(window, geom, sprites, font, art, ortho, System.IO.Path.Combine(outputDir, "anim_secondary.bmp"));
    }

    // (rig id or 0 for the hero, springs on, label): walk, then stop at StopTime.
    private static readonly (ushort RigId, bool Springs, string Label)[] s_secondaryRows =
    [
        (0, false, "Hero, no spring"),
        (0, true, "Hero, cape spring"),
        (WorldActorCatalog.FrostWolf, false, "Wolf, no spring"),
        (WorldActorCatalog.FrostWolf, true, "Wolf, tail spring"),
        (WorldActorCatalog.AshWraith, false, "Wraith, no spring"),
        (WorldActorCatalog.AshWraith, true, "Wraith, robe spring"),
    ];

    private const float StopTime = 0.5f;

    private static float SecondaryAge(int col) => 0.3f + (col * 0.06f);

    private static void RenderSecondary(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string path)
    {
        BeginPage(window, geom, ortho, s_secondaryRows.Length);
        for (int row = 0; row < s_secondaryRows.Length; row++)
        {
            (ushort rigId, bool springs, _) = s_secondaryRows[row];
            if (!TryRig(art, rigId, out CompiledVectorRig? rig) || !rig.TryGetAnimation("walk", out CompiledVectorAnimation? walk))
            {
                continue;
            }

            float speed = ActorAnimationTracker.StrideOf(walk, rig) / walk.Duration;
            ActorAnimationTracker tracker = new();
            int col = 0;
            int steps = (int)MathF.Ceiling(SecondaryAge(Columns - 1) / FrameDt);
            for (int frame = 0; frame <= steps && col < Columns; frame++)
            {
                float t = frame * FrameDt;
                Vector2 velocity = t < StopTime ? new Vector2(speed, 0f) : Vector2.Zero;
                LocomotionSample stride = tracker.Locomote(1UL, rig, velocity, t);
                RigPoseLayers spring = tracker.StepSecondary(1UL, rig, velocity.X, t);
                if (t + (FrameDt * 0.5f) < SecondaryAge(col))
                {
                    continue;
                }

                bool moving = t < StopTime;
                Vector2 foot = CellFoot(row, col);
                geom.FillCircle(foot + new Vector2(1f, 1f), 9f, new ColorRgba(0, 0, 0, 80), 12);
                // The hero wears the iron chestplate, whose cape hangs from the Cape bone.
                VisualEquipmentLoadout gear = rigId == 0 ? new VisualEquipmentLoadout(0, HeroBodySheet.IronChestplate, 0, 0, 0, 0) : default;
                VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.East, moving ? stride.Clip : "idle", moving ? stride.Time : t, isNormalized: false,
                    targetHeightOverride: RigHeight, equipment: gear, art: art, layers: springs ? spring : default);
                col++;
            }
        }

        geom.End();
        DrawLabels(window, sprites, font, ortho, "SECONDARY MOTION: WALK, STOP AT 500 MS", s_secondaryRows.Length, row => s_secondaryRows[row].Label,
            col => string.Create(CultureInfo.InvariantCulture, $"{SecondaryAge(col) * 1000f:0} ms"), path);
    }

    private const int WalkRowsPerPage = 14;
    private const float WalkRowHeight = 46f;
    private const float WalkColWidth = 132f;

    // Every monster rig's walk loop at 8 equal phases (anim_walk_cycles_1.bmp, _2.bmp), side view at one sheet height.
    private static void RenderWalkCycles(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string outputDir)
    {
        // Monster rig ids are 101..199 in catalog.cvg.json (NPCs start at 201).
        // Unknown ids resolve to a fallback rig, so each rig is listed once.
        System.Collections.Generic.List<ushort> found = [];
        System.Collections.Generic.HashSet<CompiledVectorRig> seen = [];
        for (ushort id = 101; id < 200; id++)
        {
            if (art.TryGetMonster(id, out CompiledVectorRig? candidate) && seen.Add(candidate))
            {
                found.Add(id);
            }
        }

        ushort[] ids = [.. found];
        ColorRgba black = new(0, 0, 0, 255);
        ColorRgba gold = new(250, 204, 21, 255);
        ColorRgba white = new(241, 245, 249, 255);
        ColorRgba cyan = new(125, 211, 252, 255);
        for (int page = 0; page * WalkRowsPerPage < ids.Length; page++)
        {
            int first = page * WalkRowsPerPage;
            int rows = Math.Min(WalkRowsPerPage, ids.Length - first);
            window.Device.SetClearColor(new Vector4(0.07f, 0.09f, 0.12f, 1.0f));
            window.Device.Clear(ClearBufferMask.ColorBufferBit);
            geom.Begin(ortho);
            for (int row = 0; row < rows; row++)
            {
                if (!art.TryGetMonster(ids[first + row], out CompiledVectorRig? rig) || !rig.TryGetAnimation("walk", out CompiledVectorAnimation? walk))
                {
                    continue;
                }

                for (int col = 0; col < Columns; col++)
                {
                    float x = LabelWidth + (col * WalkColWidth);
                    float y = FirstRowY + (row * WalkRowHeight);
                    geom.FillRectangle(new RectangleF(x + 2f, y + 2f, WalkColWidth - 4f, WalkRowHeight - 4f), new ColorRgba(20, 26, 38, 255));
                    Vector2 foot = new(x + (WalkColWidth * 0.5f), y + WalkRowHeight - 6f);
                    geom.DrawLine(foot - new Vector2(30f, 0f), foot + new Vector2(30f, 0f), new ColorRgba(71, 85, 105, 255), 1f);
                    VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.East, "walk", col * walk.Duration / Columns, isNormalized: false,
                        targetHeightOverride: WalkRowHeight - 10f);
                }
            }

            geom.End();
            sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
            sprites.DrawOutlinedString(font, $"MONSTER WALK CYCLES, 8 PHASES PER LOOP ({page + 1}/{(ids.Length + WalkRowsPerPage - 1) / WalkRowsPerPage})", new Vector2(16f, 14f), gold, black, 1, 1.1f);
            for (int col = 0; col < Columns; col++)
            {
                sprites.DrawOutlinedString(font, $"{col}/8", new Vector2(LabelWidth + (col * WalkColWidth) + 8f, FirstRowY - 18f), cyan, black, 1, 0.8f);
            }

            for (int row = 0; row < rows; row++)
            {
                string name = art.TryGetMonster(ids[first + row], out CompiledVectorRig? rig) ? rig.Title : "-";
                sprites.DrawOutlinedString(font, name, new Vector2(12f, FirstRowY + (row * WalkRowHeight) + 14f), white, black, 1, 0.8f);
            }

            sprites.End();
            ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, System.IO.Path.Combine(outputDir, $"anim_walk_cycles_{page + 1}.bmp"));
        }
    }

    // (rig id or 0 for the hero, speed in world units per second, label): MovementSystem walks at 250 and sprints at 450.
    private static readonly (ushort RigId, float Speed, bool StrideSynced, string Label)[] s_locomotionRows =
    [
        (0, 250f, false, "Hero 250, clock"),
        (0, 125f, true, "Hero 125 (slowed)"),
        (0, 250f, true, "Hero 250 (walk)"),
        (0, 450f, true, "Hero 450 (sprint)"),
        (WorldActorCatalog.FrostWolf, 168f, true, "Wolf 168"),
        (WorldActorCatalog.FrostWolf, 260f, true, "Wolf 260 (haste)"),
    ];

    private static void RenderLocomotion(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string path)
    {
        BeginPage(window, geom, ortho, s_locomotionRows.Length);
        for (int row = 0; row < s_locomotionRows.Length; row++)
        {
            (ushort rigId, float speed, bool synced, _) = s_locomotionRows[row];
            if (!TryRig(art, rigId, out CompiledVectorRig? rig))
            {
                continue;
            }

            ActorAnimationTracker tracker = new();
            for (int col = 0; col < Columns; col++)
            {
                float t = col * TransitionDt;
                LocomotionSample stride = synced
                    ? tracker.Locomote(0UL, rig, new Vector2(speed, 0f), t)
                    : new LocomotionSample("walk", t, 0f);
                Vector2 foot = CellFoot(row, col);
                geom.FillCircle(foot + new Vector2(1f, 1f), 9f, new ColorRgba(0, 0, 0, 80), 12);
                VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.East, stride.Clip, stride.Time, isNormalized: false,
                    targetHeightOverride: RigHeight, layers: new RigPoseLayers { RunLean = stride.RunLean });
            }
        }

        geom.End();
        DrawLabels(window, sprites, font, ortho, "LOCOMOTION AT 30 FPS: CLOCK-DRIVEN WALK VS STRIDE-SYNCED WALK / RUN", s_locomotionRows.Length,
            row => s_locomotionRows[row].Label, col => string.Create(CultureInfo.InvariantCulture, $"frame {col}"), path);
    }

    // (from clip, to clip, label): each transition is drawn twice, as a hard cut and through ActorAnimationTracker.
    private static readonly (string From, string To, string Label)[] s_transitions =
    [
        ("idle", "walk", "idle > walk"),
        ("walk", "slash_fore", "walk > slash"),
        ("slash_fore", "idle", "slash > idle"),
    ];

    private const int SwitchColumn = 2;
    private const float TransitionDt = 1f / 30f;

    private static void RenderTransitions(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string path)
    {
        if (art.DefaultCharacterRig is not { } hero)
        {
            return;
        }

        BeginPage(window, geom, ortho, s_transitions.Length * 2);
        for (int row = 0; row < s_transitions.Length * 2; row++)
        {
            (string from, string to, _) = s_transitions[row / 2];
            bool blended = row % 2 == 1;
            ActorAnimationTracker tracker = new();
            for (int col = 0; col < Columns; col++)
            {
                float t = col * TransitionDt;
                bool switched = col >= SwitchColumn;
                string clip = switched ? to : from;
                (float time, bool norm) = TransitionClipTime(hero, clip, switched ? t - (SwitchColumn * TransitionDt) : t, ending: !switched);
                RigPoseLayers layers = tracker.Update(1UL, hero, clip, time, norm, t);
                Vector2 foot = CellFoot(row, col);
                geom.FillCircle(foot + new Vector2(1f, 1f), 9f, new ColorRgba(0, 0, 0, 80), 12);
                VectorRigRenderer.DrawEntityRig(geom, hero, foot, Direction8.East, clip, time, norm, targetHeightOverride: RigHeight,
                    layers: blended ? layers : default);
            }
        }

        geom.End();
        DrawLabels(window, sprites, font, ortho, "CLIP TRANSITIONS AT 30 FPS: HARD CUT VS CROSS-FADE (SWITCH AT FRAME 2)", s_transitions.Length * 2,
            row => s_transitions[row / 2].Label + (row % 2 == 1 ? ", fade" : ", cut"),
            col => string.Create(CultureInfo.InvariantCulture, $"frame {col}"), path);
    }

    // One-shot clips (attacks) play normalized over their own duration; an attack that is the clip being left is shown
    // finishing, so it reaches its last pose on the switch frame.
    private static (float Time, bool Normalized) TransitionClipTime(CompiledVectorRig rig, string clip, float t, bool ending)
    {
        if (!rig.TryGetAnimation(clip, out CompiledVectorAnimation? anim) || anim.Loop)
        {
            return (0.3f + t, false);
        }

        float progress = ending ? 1f - ((SwitchColumn - 1) * TransitionDt / anim.Duration) + (t / anim.Duration) : t / anim.Duration;
        return (Math.Clamp(progress, 0f, 1f), true);
    }

    private static float HurtAge(int col) => col * 0.025f;

    // Seconds since death of each column: an ordinary death, and a boss's.
    private static readonly float[] s_deathAges = [0f, 0.05f, 0.14f, 0.23f, 0.33f, 0.7f, 0.8f, 0.86f];
    private static readonly float[] s_bossDeathAges = [0f, 0.12f, 0.42f, 0.9f, 1.25f, 1.7f, 2.3f, 2.5f];

    private static float JumpAge(int col) => col * 0.09f;

    private static void RenderHurt(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string path)
    {
        BeginPage(window, geom, ortho, s_hurtRows.Length);
        for (int row = 0; row < s_hurtRows.Length; row++)
        {
            (ushort rigId, _, bool boss) = s_hurtRows[row];
            if (!TryRig(art, rigId, out CompiledVectorRig? rig))
            {
                continue;
            }

            for (int col = 0; col < Columns; col++)
            {
                float age = HurtAge(col);
                float flash = age < HitWindowSeconds ? Math.Clamp((HitWindowSeconds - age) / HitWindowSeconds, 0f, 0.8f) : 0f;
                Vector2 foot = CellFoot(row, col);
                Vector2 facing = -Vector2.UnitX;
                Vector2 offset = Vector2.Zero;
                Vector2? squash = null;
                if (rigId != 0)
                {
                    // Same composition as WorldActorRenderer.DrawRemoteEntity: push along -facing, squash, bosses at 40 %.
                    (float distance, Vector2 scale) = MonsterHurtPose.Sample(age, boss ? 0.4f : 1f);
                    offset = -facing * distance;
                    squash = scale;
                }

                geom.FillCircle(foot + new Vector2(1f, 1f), 9f, new ColorRgba(0, 0, 0, 80), 12);
                // The additive hurt layer, as WorldActorRenderer composes it for monsters and players.
                float hurtWeight = MonsterHurtPose.Weight(age) * (boss ? 0.4f : 1f);
                VectorRigRenderer.DrawEntityRig(geom, rig, foot + offset, Direction8.West, "idle", 0.3f, isNormalized: false,
                    targetHeightOverride: RigHeight, hitFlash: flash, extraStretch: squash, layers: new RigPoseLayers { HurtWeight = hurtWeight, HitRemaining = age < 0f ? 0f : MathF.Max(0f, HitWindowSeconds - age) });
            }
        }

        geom.End();
        DrawLabels(window, sprites, font, ortho, "HURT: HIT AT 0 MS, ATTACKER TO THE LEFT", s_hurtRows.Length, row => s_hurtRows[row].Label,
            col => string.Create(CultureInfo.InvariantCulture, $"{HurtAge(col) * 1000f:0} ms"), path);
    }

    // One row per death style at full quality, then what Reduce Motion and Low make of a collapse.
    private static void RenderDeath(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string path, bool boss)
    {
        float[] ages = boss ? s_bossDeathAges : s_deathAges;
        (ushort RigId, string Label, bool ReduceMotion, bool Low)[] rows = boss ? s_bossDeathRows : s_styleDeathRows;
        BeginPage(window, geom, ortho, rows.Length);
        DeathCellPainter cells = new();
        JumpDustVfx dust = new();
        for (int row = 0; row < rows.Length; row++)
        {
            (ushort rigId, _, bool reduceMotion, bool low) = rows[row];
            if (!art.TryGetMonster(rigId, out CompiledVectorRig? rig))
            {
                continue;
            }

            MonsterDeathTimeline timeline = MonsterDeathTimeline.For(boss ? MonsterRank.Boss : MonsterRank.Normal, low);
            for (int col = 0; col < Columns; col++)
            {
                float t = ages[col];
                Vector2 foot = CellFoot(row, col);
                MonsterDeathFrame frame = MonsterDeathPose.Sample(t, rig.DeathStyle, in timeline, reduceMotion);
                if (frame.Opacity >= 0.5f)
                {
                    geom.FillCircle(foot + new Vector2(frame.Push + 1f, 1f), 9f, new ColorRgba(0, 0, 0, 80), 12);
                }

                cells.BeginFrame();
                if (frame.Opacity > 0f)
                {
                    DyingMonsterPresenter.DrawBody(geom, rig, art, foot, Vector2.UnitX, Vector2.UnitX, RigHeight, new FallenPose("idle", 0.3f, false), in frame,
                        t < timeline.LandSeconds ? RigOverlay.HostileEyes : RigOverlay.Still);
                }

                if (!reduceMotion)
                {
                    cells.Draw(geom, in timeline, t, foot + new Vector2(frame.Push, 0f), 9f, RigHeight, false, rig.ImpactMaterial, rigId);
                    if (rig.DeathStyle != MonsterDeathStyle.Dissolve && t >= timeline.LandSeconds && t < timeline.LandSeconds + 0.25f)
                    {
                        dust.Update(1f);
                        dust.SpawnLanding(foot + new Vector2(frame.Push, 0f), 9f, 0.6f, false);
                        dust.Update(t - timeline.LandSeconds + 0.02f);
                        dust.Draw(geom);
                        dust.Update(1f);
                    }
                }
            }
        }

        geom.End();
        DrawLabels(window, sprites, font, ortho, boss ? "BOSS DEATH: KILLED AT 0 MS, BLOW FROM THE LEFT" : "DEATH: KILLED AT 0 MS, BLOW FROM THE LEFT", rows.Length,
            row => rows[row].Label,
            col => string.Create(CultureInfo.InvariantCulture, $"{ages[col] * 1000f:0} ms"), path);
    }

    private static void RenderJump(IGameWindow window, GeometryBatch geom, SpriteBatch sprites, BitmapFont font, VectorArtLibrary art, Matrix4x4 ortho, string path)
    {
        BeginPage(window, geom, ortho, s_jumpRows.Length, JumpSlots);
        JumpDustVfx dust = new();
        for (int row = 0; row < s_jumpRows.Length; row++)
        {
            (ushort rigId, Direction8 facing, _) = s_jumpRows[row];
            if (!TryRig(art, rigId, out CompiledVectorRig? rig))
            {
                continue;
            }

            JumpMotionTracker tracker = new();
            int col = 0;
            int steps = (int)MathF.Ceiling(JumpAge(Columns - 1) / FrameDt);
            for (int frame = 0; frame <= steps && col < Columns; frame++)
            {
                float t = frame * FrameDt;
                float height = t < JumpSystem.DefaultDurationSeconds
                    ? JumpSystem.EvaluateArcHeight(t / JumpSystem.DefaultDurationSeconds, JumpSystem.DefaultPeakHeight)
                    : 0f;
                Vector2 foot = CellFoot(row * JumpSlots, col) + new Vector2(0f, (JumpSlots - 1) * RowHeight / Zoom);
                JumpVisualState pose = tracker.Sample(1UL, height, t, foot, 7f, isWater: false, suppressArmPose: false, dust);
                if (t + (FrameDt * 0.5f) < JumpAge(col))
                {
                    continue;
                }

                // Rigs are drawn at sheet scale, so the world jump height is scaled the same way.
                float lift = height * RigHeight / MathF.Max(1f, rig.WorldHeight);
                geom.FillCircle(foot + new Vector2(1f, 1f), 9f * (1f - (0.4f * height / JumpSystem.DefaultPeakHeight)), new ColorRgba(0, 0, 0, 80), 12);
                VectorRigRenderer.DrawEntityRig(geom, rig, foot - new Vector2(0f, lift), facing, "idle", 0.3f, isNormalized: false,
                    targetHeightOverride: RigHeight, jumpPose: pose);
                col++;
            }
        }

        geom.End();
        DrawLabels(window, sprites, font, ortho, "JUMP: TAKE-OFF AT 0 MS, 120 HZ", s_jumpRows.Length, row => s_jumpRows[row].Label,
            col => string.Create(CultureInfo.InvariantCulture, $"{JumpAge(col) * 1000f:0} ms"), path, JumpSlots);
    }

    private static bool TryRig(VectorArtLibrary art, ushort rigId, out CompiledVectorRig rig)
    {
        CompiledVectorRig? found = rigId == 0 ? art.DefaultCharacterRig : (art.TryGetMonster(rigId, out CompiledVectorRig? monster) ? monster : null);
        rig = found!;
        return found is not null;
    }

    // Every rig is drawn at one sheet height, so poses compare across sizes.
    private const float RigHeight = 34f;

    private static Vector2 CellFoot(int row, int col) =>
        new((LabelWidth + (col * ColWidth) + (ColWidth * 0.5f)) / Zoom, (FirstRowY + (row * RowHeight) + (RowHeight * 0.84f)) / Zoom);

    private static void BeginPage(IGameWindow window, GeometryBatch geom, Matrix4x4 ortho, int rows, int slots = 1)
    {
        window.Device.SetClearColor(new Vector4(0.07f, 0.09f, 0.12f, 1.0f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * ortho);
        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < Columns; col++)
            {
                float x = LabelWidth + (col * ColWidth);
                float y = FirstRowY + (row * slots * RowHeight);
                geom.FillRectangle(new RectangleF((x + 3f) / Zoom, (y + 3f) / Zoom, (ColWidth - 6f) / Zoom, ((slots * RowHeight) - 6f) / Zoom), new ColorRgba(20, 26, 38, 255));
            }
        }
    }

    private static void DrawLabels(IGameWindow window, SpriteBatch sprites, BitmapFont font, Matrix4x4 ortho, string title, int rows, Func<int, string> rowLabel, Func<int, string> colLabel, string path, int slots = 1)
    {
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        ColorRgba black = new(0, 0, 0, 255);
        ColorRgba gold = new(250, 204, 21, 255);
        ColorRgba white = new(241, 245, 249, 255);
        ColorRgba cyan = new(125, 211, 252, 255);
        sprites.DrawOutlinedString(font, title, new Vector2(16f, 14f), gold, black, 1, 1.1f);
        for (int col = 0; col < Columns; col++)
        {
            sprites.DrawOutlinedString(font, colLabel(col), new Vector2(LabelWidth + (col * ColWidth) + 8f, FirstRowY - 18f), cyan, black, 1, 0.8f);
        }

        for (int row = 0; row < rows; row++)
        {
            sprites.DrawOutlinedString(font, rowLabel(row), new Vector2(12f, FirstRowY + (row * slots * RowHeight) + 40f), white, black, 1, 0.9f);
        }

        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
    }
}
