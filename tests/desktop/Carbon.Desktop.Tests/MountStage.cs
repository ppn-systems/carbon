// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Tests;

/// <summary>One rider on one mount, played by the presenter as the world would, and drawn without a GPU.</summary>
internal sealed class MountStage
{
    public const ulong Rider = 90001UL;
    public const float ArtPixel = 1.5f;

    public static readonly VectorArtLibrary Art =
        VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory() ?? throw new InvalidOperationException("art root not found"));

    public static readonly ImpactFeelOptions Full = ImpactFeelOptions.Default;
    public static readonly ImpactFeelOptions Reduced = new(ReduceMotion: true);

    public MountStage() => this.Presenter = new MountChoreography(Art, new ActorAnimationTracker());

    public MountChoreography Presenter { get; }

    public static Vector2 Foot => new(200f, 200f);

    public static CompiledMountArt Mount(uint item) =>
        Art.TryGetMount(item, out CompiledMountArt? mount) ? mount : throw new InvalidOperationException($"no mount {item}");

    public static float GallopSpeed(float mountSpeed) => 180f * mountSpeed;

    public MountScene Frame(
        CompiledMountArt? ridden,
        float time,
        Direction8 direction = Direction8.East,
        Vector2 velocity = default,
        ImpactFeelOptions? feel = null,
        ActorVisualEffectMask effects = ActorVisualEffectMask.None,
        bool acting = false,
        bool detailed = true,
        ulong rider = Rider)
    {
        RiderMoment moment = new(rider, ridden, Foot, direction, velocity, acting, effects, true);
        return this.Presenter.Prepare(in moment, feel ?? Full, detailed, time);
    }

    /// <summary>Both rigs of a scene.</summary>
    public HeadlessGeometry Draw(in MountScene scene)
    {
        HeadlessGeometry geometry = new(ArtPixel);
        MountPresenter.DrawBehind(geometry.Batch, in scene);
        MountPresenter.DrawFront(geometry.Batch, in scene);
        return geometry;
    }

    /// <summary>The part of the figure the given bones draw, as it sits in this scene.</summary>
    public static HeadlessGeometry Figure(CompiledVectorRig hero, in MountScene scene, params VectorBoneId[] parts)
    {
        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        _ = hero.TryGetAnimation(scene.RiderClip!, out CompiledVectorAnimation? clip);
        CompiledVectorRig.SampleClip(clip!, 0f, isNormalized: false, bones);
        for (int i = 0; i < bones.Length; i++)
        {
            bones[i].TiltRadians = scene.RiderTilt;
        }

        HeadlessGeometry geometry = new(ArtPixel);
        float scale = hero.WorldHeight / hero.DesignHeight;
        RigShapePainter.DrawPassShapes(
            geometry.Batch,
            hero,
            hero.Shapes.Where(s => parts.Contains(s.Bone)).ToArray(),
            in bones,
            scene.RiderFoot,
            scene.Mirrored ? -scale : scale,
            scale,
            isSouth: scene.View == RigView.Front,
            isSide: scene.View == RigView.Side,
            isNorth: scene.View == RigView.Back,
            capePass: false,
            hitFlash: 0f,
            CharacterPalette.Default,
            hero.SupportsModularHuman,
            255,
            RigOverlay.None);
        return geometry;
    }

    /// <summary>The half-unit cells the queued triangles cover, relative to <paramref name="origin"/>.</summary>
    public static HashSet<(int X, int Y)> Cells(HeadlessGeometry geometry, Vector2 origin = default)
    {
        const float Step = 0.5f;
        HashSet<(int, int)> cells = [];
        ReadOnlySpan<ushort> indices = geometry.Indices;
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            Vector2 a = At(geometry, indices[i]) - origin;
            Vector2 b = At(geometry, indices[i + 1]) - origin;
            Vector2 c = At(geometry, indices[i + 2]) - origin;
            float area = Cross(b - a, c - a);
            if (MathF.Abs(area) < 0.01f)
            {
                continue;
            }

            Vector2 min = Vector2.Min(a, Vector2.Min(b, c));
            Vector2 max = Vector2.Max(a, Vector2.Max(b, c));
            for (int y = (int)MathF.Floor(min.Y / Step); y <= (int)MathF.Ceiling(max.Y / Step); y++)
            {
                for (int x = (int)MathF.Floor(min.X / Step); x <= (int)MathF.Ceiling(max.X / Step); x++)
                {
                    Vector2 p = new((x + 0.5f) * Step, (y + 0.5f) * Step);
                    float u = Cross(b - a, p - a) / area;
                    float v = Cross(p - a, c - a) / area;
                    if (u >= 0f && v >= 0f && u + v <= 1f)
                    {
                        _ = cells.Add((x, y));
                    }
                }
            }
        }

        return cells;
    }

    private static Vector2 At(HeadlessGeometry geometry, int index)
    {
        Vector3 position = geometry.Vertices[index].Position;
        return new Vector2(position.X, position.Y);
    }

    private static float Cross(Vector2 a, Vector2 b) => (a.X * b.Y) - (a.Y * b.X);
}
