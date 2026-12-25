// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Combat;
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
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.ScreenshotTool;

/// <summary>
/// World boss sheet (<c>bosses_showcase.bmp</c> from <c>--showcase</c>): one row per land boss from prompt #14 showing
/// its idle views, walk, signature attack (telegraph + shipped VFX sprite), the shared hurt recoil and death collapse,
/// and the enrage aura (<see cref="BossEnrage"/>).
/// </summary>
internal static class BossShowcaseSheet
{
    private const float FirstColX = 84f;
    private const float ColWidth = 159f;
    private const float RigScale = 1.9f; // rigs drawn at worldHeight x RigScale so relative boss sizes stay honest

    private static readonly string[] s_columns = ["IDLE S", "IDLE E", "IDLE N", "WALK", "SIGNATURE", "HURT", "DEATH", "ENRAGED"];

    // (archetype, name, lair biomes, drop, signature attack kind, shape, area radius, half-angle degrees, impact VFX).
    private static readonly (ushort ArchetypeId, string Name, string Lair, string Drop, AttackKind Kind, AttackAreaShape Shape, float Radius, float HalfAngleDeg, VfxClipId Vfx)[] s_bosses =
    [
        (ArtShowcaseRunner.ElderRootwarden, "ELDER ROOTWARDEN", "AncientForest / BlossomWoods", "Rootwarden Heart", AttackKind.Spell, AttackAreaShape.Circle, 86f, 0f, VfxClipId.SmokeSlamLarge),
        (ArtShowcaseRunner.MireMatriarch, "MIRE MATRIARCH", "MistySwamp / TropicalJungle", "Matriarch Gland", AttackKind.Spell, AttackAreaShape.Circle, 90f, 0f, VfxClipId.PoisonGasRing),
        (ArtShowcaseRunner.TempestRoc, "TEMPEST ROC", "AlpinePeaks", "Tempest Plume", AttackKind.Spell, AttackAreaShape.Circle, 56f, 0f, VfxClipId.LightningStrikeLarge),
    ];

    // Round 4 phased bosses (archetypes 138-140, data-only), on their own page so the rows keep their height.
    private static readonly (ushort ArchetypeId, string Name, string Lair, string Drop, AttackKind Kind, AttackAreaShape Shape, float Radius, float HalfAngleDeg, VfxClipId Vfx)[] s_round4Bosses =
    [
        (138, "SUN SCARAB PHARAOH", "DuneDesert / Savanna", "Pharaoh's Ankh", AttackKind.Spell, AttackAreaShape.Cone, 150f, 32f, VfxClipId.PoisonGasBurst),
        (139, "TIDECALLER HYDRA", "BeachSand / LushPlains", "Hydra Fang", AttackKind.Spell, AttackAreaShape.Cone, 160f, 26f, VfxClipId.AcidPool),
        (140, "GNOLL WARCHIEF", "Savanna", "Warchief Banner", AttackKind.Leap, AttackAreaShape.Circle, 56f, 0f, VfxClipId.ShockwaveCircle),
    ];

    // Core land bosses (archetypes 115-116) on their own page.
    private static readonly (ushort ArchetypeId, string Name, string Lair, string Drop, AttackKind Kind, AttackAreaShape Shape, float Radius, float HalfAngleDeg, VfxClipId Vfx)[] s_coreLandBosses =
    [
        (Carbon.Progression.Actors.WorldActorCatalog.CrimsonOverlord, "CRIMSON OVERLORD", "VolcanicAshland / RedMesa", "Demon Ember", AttackKind.Spell, AttackAreaShape.Circle, 92f, 0f, VfxClipId.InfernoCataclysm),
        (Carbon.Progression.Actors.WorldActorCatalog.GlacialTitan, "GLACIAL TITAN", "FrozenTundra / AlpinePeaks", "Mana Crystal", AttackKind.Spell, AttackAreaShape.Circle, 76f, 0f, VfxClipId.TidalFrostDome),
    ];

    /// <summary>Renders the boss sheet and captures it to <paramref name="path"/>.</summary>
    /// <param name="window">Showcase window.</param>
    /// <param name="geom">Geometry batch.</param>
    /// <param name="sprites">Sprite batch for VFX and labels.</param>
    /// <param name="font">Label font.</param>
    /// <param name="art">Vector art library.</param>
    /// <param name="vfx">Loaded VFX sprite sheets.</param>
    /// <param name="ortho">Screen projection.</param>
    /// <param name="path">BMP output path.</param>
    public static void Render(
        IGameWindow window,
        GeometryBatch geom,
        SpriteBatch sprites,
        BitmapFont font,
        VectorArtLibrary art,
        SpriteVfxLibrary vfx,
        Matrix4x4 ortho,
        string path) => RenderPage(window, geom, sprites, font, art, vfx, ortho, s_bosses, "WORLD BOSSES - ANIMATION, VFX & ENRAGE", path);

    /// <summary>Renders the round 4 phased bosses on a second page.</summary>
    /// <param name="window">Showcase window.</param>
    /// <param name="geom">Geometry batch.</param>
    /// <param name="sprites">Sprite batch for VFX and labels.</param>
    /// <param name="font">Label font.</param>
    /// <param name="art">Vector art library.</param>
    /// <param name="vfx">Loaded VFX sprite sheets.</param>
    /// <param name="ortho">Screen projection.</param>
    /// <param name="path">BMP output path.</param>
    public static void RenderRound4(
        IGameWindow window,
        GeometryBatch geom,
        SpriteBatch sprites,
        BitmapFont font,
        VectorArtLibrary art,
        SpriteVfxLibrary vfx,
        Matrix4x4 ortho,
        string path) => RenderPage(window, geom, sprites, font, art, vfx, ortho, s_round4Bosses, "PHASED BOSSES - ANIMATION, VFX & ENRAGE", path);

    /// <summary>Renders the core land bosses (Crimson Overlord and Glacial Titan) on a third page.</summary>
    /// <param name="window">Showcase window.</param>
    /// <param name="geom">Geometry batch.</param>
    /// <param name="sprites">Sprite batch for VFX and labels.</param>
    /// <param name="font">Label font.</param>
    /// <param name="art">Vector art library.</param>
    /// <param name="vfx">Loaded VFX sprite sheets.</param>
    /// <param name="ortho">Screen projection.</param>
    /// <param name="path">BMP output path.</param>
    public static void RenderCoreLandBosses(
        IGameWindow window,
        GeometryBatch geom,
        SpriteBatch sprites,
        BitmapFont font,
        VectorArtLibrary art,
        SpriteVfxLibrary vfx,
        Matrix4x4 ortho,
        string path) => RenderPage(window, geom, sprites, font, art, vfx, ortho, s_coreLandBosses, "LAND LAIR BOSSES - ANIMATION, VFX & ENRAGE", path);

    private static void RenderPage(
        IGameWindow window,
        GeometryBatch geom,
        SpriteBatch sprites,
        BitmapFont font,
        VectorArtLibrary art,
        SpriteVfxLibrary vfx,
        Matrix4x4 ortho,
        (ushort ArchetypeId, string Name, string Lair, string Drop, AttackKind Kind, AttackAreaShape Shape, float Radius, float HalfAngleDeg, VfxClipId Vfx)[] bosses,
        string title,
        string path)
    {
        window.Device.SetClearColor(new Vector4(0.06f, 0.08f, 0.11f, 1.0f));
        window.Device.Clear(ClearBufferMask.ColorBufferBit);
        float rowHeight = (window.Height - 66f) / bosses.Length;

        geom.Begin(ortho);
        for (int row = 0; row < bosses.Length; row++)
        {
            float top = 66f + (row * rowHeight);
            geom.FillRectangle(new RectangleF(10f, top + 2f, window.Width - 20f, rowHeight - 6f), new ColorRgba(17, 23, 33, 255));
        }

        for (int row = 0; row < bosses.Length; row++)
        {
            (ushort archId, _, _, _, AttackKind kind, AttackAreaShape shape, float worldRadius, float halfDeg, _) = bosses[row];
            if (!art.TryGetMonster(archId, out CompiledVectorRig? rig))
            {
                continue;
            }

            float footY = 66f + ((row + 1) * rowHeight) - 22f;
            float height = rig.WorldHeight * RigScale;
            float sheetRadius = MathF.Min(68f, worldRadius * RigScale * 0.5f);
            for (int col = 0; col < s_columns.Length; col++)
            {
                Vector2 foot = new(FirstColX + (col * ColWidth), footY);
                geom.FillCircle(foot, 26f, new ColorRgba(0, 0, 0, 80), 18);
                DrawCell(geom, rig, col, foot, height, kind, shape, sheetRadius, halfDeg);
            }
        }

        geom.End();

        DrawSignatureVfx(sprites, art, vfx, ortho, bosses, rowHeight, additivePass: false);
        DrawSignatureVfx(sprites, art, vfx, ortho, bosses, rowHeight, additivePass: true);

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: ortho);
        ColorRgba black = new(0, 0, 0, 255);
        ColorRgba gold = new(250, 204, 21, 255);
        ColorRgba white = new(241, 245, 249, 255);
        ColorRgba cyan = new(125, 211, 252, 255);
        sprites.DrawOutlinedString(font, title, new Vector2(20f, 14f), gold, black, 1, 1.25f);
        for (int col = 0; col < s_columns.Length; col++)
        {
            float width = font.MeasureString(s_columns[col], scale: 0.85f).Width;
            sprites.DrawOutlinedString(font, s_columns[col], new Vector2(FirstColX + (col * ColWidth) - (width * 0.5f), 44f), cyan, black, 1, 0.85f);
        }

        for (int row = 0; row < bosses.Length; row++)
        {
            (_, string name, string lair, string drop, _, _, _, _, _) = bosses[row];
            float top = 66f + (row * rowHeight);
            sprites.DrawOutlinedString(font, name, new Vector2(18f, top + 6f), white, black, 1, 0.95f);
            sprites.DrawOutlinedString(font, $"Lair: {lair}   Drop: {drop}", new Vector2(220f, top + 8f), gold, black, 1, 0.8f);
        }

        sprites.End();
        ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, path);
    }

    private static void DrawSignatureVfx(SpriteBatch sprites, VectorArtLibrary art, SpriteVfxLibrary vfx, Matrix4x4 ortho, (ushort ArchetypeId, string Name, string Lair, string Drop, AttackKind Kind, AttackAreaShape Shape, float Radius, float HalfAngleDeg, VfxClipId Vfx)[] bosses, float rowHeight, bool additivePass)
    {
        sprites.Begin(DepthSortMode.Immediate, additivePass ? BlendState.Additive : BlendState.NonPremultiplied, transformMatrix: ortho);
        for (int row = 0; row < bosses.Length; row++)
        {
            (ushort archId, _, _, _, AttackKind kind, _, float worldRadius, _, VfxClipId clipId) = bosses[row];
            if (!vfx.TryGet(clipId, out SpriteVfxLibrary.LoadedClip clip) || clip.DefaultAdditive != additivePass || !art.TryGetMonster(archId, out _))
            {
                continue;
            }

            float footY = 66f + ((row + 1) * rowHeight) - 22f;
            Vector2 foot = new(FirstColX + (4 * ColWidth), footY);
            Vector2 impact = SignatureTarget(foot, kind, MathF.Min(68f, worldRadius * RigScale * 0.5f));
            RectangleF src = clip.Frames[clip.Frames.Length / 2];
            float scale = MathF.Min(1.6f, 120f / MathF.Max(1f, src.Width));
            sprites.Draw(clip.Texture, impact, src, ColorRgba.White, 0f, clip.Origin, new Vector2(scale, scale), SpriteEffects.None, 0f, 0f, 0);
        }

        sprites.End();
    }

    private static Vector2 SignatureTarget(Vector2 foot, AttackKind kind, float radius) =>
        kind == AttackKind.Spell ? foot + new Vector2(MathF.Min(40f, radius * 0.5f), -30f) : foot + new Vector2(radius, -10f);

    private static void DrawCell(
        GeometryBatch geom,
        CompiledVectorRig rig,
        int col,
        Vector2 foot,
        float height,
        AttackKind kind,
        AttackAreaShape shape,
        float radius,
        float halfDeg)
    {
        switch (col)
        {
            case 0:
                VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.South, "idle", 0.3f, isNormalized: false, targetHeightOverride: height);
                break;
            case 1:
                VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.East, "idle", 0.6f, isNormalized: false, targetHeightOverride: height);
                break;
            case 2:
                VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.North, "idle", 0.9f, isNormalized: false, targetHeightOverride: height);
                break;
            case 3:
                VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.East, "walk", 0.2f, isNormalized: true, targetHeightOverride: height);
                break;
            case 4:
                {
                    string clip = MonsterAttackAnimator.ResolveClip(rig, kind);
                    AttackPhaseMarks marks = rig.TryGetAnimation(clip, out CompiledVectorAnimation? anim) ? anim.PhaseMarks : AttackPhaseMarks.Default;
                    Vector2 target = SignatureTarget(foot, kind, radius);
                    AttackPhaseView view = new(kind, AttackPhase.Windup, 0.85f, target, Vector2.UnitX, radius, halfDeg * (MathF.PI / 180f), shape);
                    AttackTelegraphRenderer.Draw(geom, foot, view, 1.3f);
                    VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.East, clip, MonsterAttackAnimator.ToClipTime(AttackPhase.Active, 0.2f, in marks),
                        isNormalized: true, targetHeightOverride: height);
                    break;
                }

            case 5:
                {
                    // Same recoil the world renderer applies: bosses take 40% amplitude.
                    (float offset, Vector2 stretch) = MonsterHurtPose.Sample(0.05f, 0.4f);
                    VectorRigRenderer.DrawEntityRig(geom, rig, foot + new Vector2(-offset, 0f), Direction8.East, "idle", 0.3f, isNormalized: false,
                        targetHeightOverride: height, hitFlash: 0.7f, extraStretch: stretch);
                    break;
                }

            case 6:
                {
                    MonsterDeathTimeline timeline = MonsterDeathTimeline.For(MonsterRank.Boss, low: false);
                    MonsterDeathFrame fallen = MonsterDeathPose.Sample(timeline.FadeSeconds, rig.DeathStyle, in timeline, reduceMotion: false);
                    VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.East, "idle", 0.3f, isNormalized: false, targetHeightOverride: height,
                        opacity: fallen.Opacity, squashY: fallen.Scale.Y, tilt: fallen.TiltRadians,
                        extraStretch: new Vector2(fallen.Scale.X, 1f));
                    break;
                }

            default:
                // With a pixel size set the sheet shows the flames and tagged shapes of the presets above Low.
                geom.MinLineThickness = RigScale;
                VectorRigRenderer.DrawEntityRig(geom, rig, foot, Direction8.South, "idle", 0.5f, isNormalized: false, targetHeightOverride: height,
                    overlays: RigOverlay.Rage | RigOverlay.HostileEyes | RigOverlay.EliteCrown, overlayTime: 0.35f);
                geom.MinLineThickness = 0f;
                break;
        }
    }
}
