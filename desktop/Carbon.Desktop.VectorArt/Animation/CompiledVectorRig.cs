// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Batching.Common;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.VectorArt.Animation;

/// <summary>
/// Pre-compiled, immutable articulated vector rig for a character preset, monster, or NPC loaded from <c>.cvg.json</c>.
/// </summary>
public sealed class CompiledVectorRig
{
    private CompiledVectorShape[]? _lowShapes;
    private readonly Vector2[] _bonePivots;
    private readonly Dictionary<string, CompiledVectorAnimation> _animations;

    /// <summary>Initializes a compiled vector rig.</summary>
    public CompiledVectorRig(
        string id,
        string title,
        byte level,
        ColorRgba accentColor,
        float designHeight,
        float worldHeight,
        float headTopOffset,
        Vector2 southGrip,
        Vector2 sideGrip,
        Vector2 northGrip,
        Vector2[] bonePivots,
        CompiledVectorShape[] shapes,
        Dictionary<string, CompiledVectorAnimation> animations,
        bool supportsModularHuman = false)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        ArgumentNullException.ThrowIfNull(animations);

        this.Id = id;
        this.Title = title;
        this.Level = level;
        this.AccentColor = accentColor;
        this.DesignHeight = MathF.Max(1f, designHeight);
        this.WorldHeight = MathF.Max(1f, worldHeight);
        this.HeadTopOffset = headTopOffset;
        this.SouthGrip = southGrip;
        this.SideGrip = sideGrip;
        this.NorthGrip = northGrip;
        _bonePivots = bonePivots is not null && bonePivots.Length == (int)VectorBoneId.Count
            ? bonePivots
            : new Vector2[(int)VectorBoneId.Count];
        this.Shapes = shapes;
        _animations = animations;
        this.SupportsModularHuman = supportsModularHuman;
        this.SouthPortraitBounds = ComputePortraitBounds(shapes, VectorFacingFilter.South, this.DesignHeight);
        this.SidePortraitBounds = ComputePortraitBounds(shapes, VectorFacingFilter.Side, this.DesignHeight);
        this.NorthPortraitBounds = ComputePortraitBounds(shapes, VectorFacingFilter.North, this.DesignHeight);
    }

    /// <summary>Pre-computed design-space South facing bounds <c>(minX, minY, maxX, maxY)</c> for O(1) portrait framing.</summary>
    public Vector4 SouthPortraitBounds { get; private set; }

    /// <summary>Pre-computed design-space Side facing bounds <c>(minX, minY, maxX, maxY)</c> for O(1) portrait framing.</summary>
    public Vector4 SidePortraitBounds { get; private set; }

    /// <summary>Pre-computed design-space North facing bounds <c>(minX, minY, maxX, maxY)</c> for O(1) portrait framing.</summary>
    public Vector4 NorthPortraitBounds { get; private set; }

    /// <summary>Whether modular skin/hair/face and armor overlays composite onto this rig.</summary>
    public bool SupportsModularHuman { get; }

    /// <summary>
    /// Gets this rig without the shapes of <paramref name="bones"/>, framed to what is left. Everything else, clips
    /// included, is this rig's. A portrait without legs is such a copy.
    /// </summary>
    public CompiledVectorRig Without(params ReadOnlySpan<VectorBoneId> bones) => this.Keeping(this.Shapes, bones);

    /// <summary>Gets the bust of the rig: no legs, and nothing that stands on the ground or flies off beside it.</summary>
    public CompiledVectorRig Bust() =>
        this.Keeping(this.BustShapes ?? this.Shapes, [VectorBoneId.LegLeft, VectorBoneId.LegRight]);

    /// <summary>Gets the shapes a bust starts from; <see langword="null"/> when that is all of them.</summary>
    public CompiledVectorShape[]? BustShapes { private get; init; }

    private CompiledVectorRig Keeping(CompiledVectorShape[] shapes, ReadOnlySpan<VectorBoneId> bones)
    {
        List<CompiledVectorShape> kept = new(shapes.Length);
        foreach (CompiledVectorShape shape in shapes)
        {
            if (!bones.Contains(shape.Bone))
            {
                kept.Add(shape);
            }
        }

        CompiledVectorRig copy = (CompiledVectorRig)this.MemberwiseClone();
        copy.Shapes = [.. kept];
        copy._lowShapes = null;
        copy.SouthPortraitBounds = ComputePortraitBounds(copy.Shapes, VectorFacingFilter.South, copy.DesignHeight);
        copy.SidePortraitBounds = ComputePortraitBounds(copy.Shapes, VectorFacingFilter.Side, copy.DesignHeight);
        copy.NorthPortraitBounds = ComputePortraitBounds(copy.Shapes, VectorFacingFilter.North, copy.DesignHeight);
        return copy;
    }

    /// <summary>Gets the anatomical joint rotation pivot (in design-space pixels relative to feet) for <paramref name="bone"/>.</summary>
    public Vector2 GetBonePivot(VectorBoneId bone)
    {
        int idx = (int)bone;
        return (uint)idx < (uint)_bonePivots.Length ? _bonePivots[idx] : Vector2.Zero;
    }

    /// <summary>Blueprint identifier.</summary>
    public string Id { get; }

    /// <summary>UI display title.</summary>
    public string Title { get; }

    /// <summary>Display level / tier.</summary>
    public byte Level { get; }

    /// <summary>UI theme accent color.</summary>
    public ColorRgba AccentColor { get; }

    /// <summary>Native rig height in design coordinates.</summary>
    public float DesignHeight { get; }

    /// <summary>Target rendered height in world units.</summary>
    public float WorldHeight { get; }

    /// <summary>World-space vertical clearance above entity center for nameplates &amp; bars.</summary>
    public float HeadTopOffset { get; }

    /// <summary>South weapon hand anchor.</summary>
    public Vector2 SouthGrip { get; }

    /// <summary>East/West profile weapon hand anchor.</summary>
    public Vector2 SideGrip { get; }

    /// <summary>North weapon hand anchor.</summary>
    public Vector2 NorthGrip { get; }

    /// <summary>Ordered vector primitives composing the rig.</summary>
    public CompiledVectorShape[] Shapes { get; private set; }

    /// <summary>Gets the calm shapes without the passing ones (sparks), which the Low preset draws.</summary>
    public CompiledVectorShape[] LowShapes
    {
        get => _lowShapes ?? this.Shapes;
        init => _lowShapes = value;
    }

    /// <summary>Gets what the rig wears after dark (<c>afterDark</c>), or <see langword="null"/> when it changes nothing.</summary>
    public CompiledRigDress? Night { get; init; }

    /// <summary>Gets the highest point the head, headgear, body and cape draw, in rig units (negative is up).</summary>
    public float DrawnTop { get; init; }

    /// <summary>Gets the look of the second boss phase, or <see langword="null"/> when the rig looks the same.</summary>
    public RigPhaseArt? SecondPhaseArt { get; init; }

    /// <summary>Gets the look of an enraged boss, or <see langword="null"/> when the rig looks the same.</summary>
    public RigPhaseArt? RageArt { get; init; }

    /// <summary>Gets the look of <paramref name="phase"/>, or <see langword="null"/> when it is the calm one.</summary>
    /// <param name="phase">Visual phase.</param>
    /// <returns>The phase's own shapes and eye colour.</returns>
    public RigPhaseArt? ArtFor(RigPhase phase) => phase switch
    {
        RigPhase.Second => this.SecondPhaseArt,
        RigPhase.Rage => this.RageArt,
        RigPhase.Calm or _ => null,
    };

    /// <summary>Gets a value indicating whether the art catalog marks this monster rig as an elite variant.</summary>
    public bool IsElite { get; init; }

    /// <summary>
    /// Gets the horizontal scale the modular chest armor, pauldrons and cape use on this body (1 = the male human torso,
    /// ADR-042 D11), so the same equipment fits every body rig of one skeleton.
    /// </summary>
    public float TorsoWidthScale { get; init; } = 1f;

    /// <summary>Gets the Cape bone spring (<c>secondary.cape</c>; disabled when unset, ADR-063).</summary>
    public SecondaryMotionConfig CapeSpring { get; init; }

    /// <summary>Gets the Tail bone spring (<c>secondary.tail</c>; disabled when unset, ADR-063).</summary>
    public SecondaryMotionConfig TailSpring { get; init; }

    /// <summary>Gets the clip this monster plays for a melee attack (<c>meleeClip</c>), or <see langword="null"/> for <c>attack</c>.</summary>
    public string? MeleeClip { get; init; }

    /// <summary>Gets the tremble amplitude, in world units, over the end of an attack wind-up (<c>windupTremble</c>; 0 for none).</summary>
    public float WindupTremble { get; init; }

    /// <summary>Gets the clip each skill action plays on this character rig (<c>skillClips</c>); empty when unset.</summary>
    public Dictionary<ActionAnimationKind, string> SkillClips { get; init; } = [];

    /// <summary>Gets the face and hair of a person's rig (<c>look</c>), or <see langword="null"/> for a rig without one.</summary>
    public RigLook? Look { get; init; }

    /// <summary>Gets how a killed monster with this rig leaves the world (<c>deathStyle</c>).</summary>
    public MonsterDeathStyle DeathStyle { get; init; }

    /// <summary>Gets how the monster arrives; <see langword="null"/> for a rig that is no monster's.</summary>
    public ArrivalKind? Arrival { get; init; }

    /// <summary>Gets whether it flies.</summary>
    public bool Flies { get; init; }

    /// <summary>Gets what the rig is made of when it is struck (<c>impactMaterial</c>).</summary>
    public ImpactMaterial ImpactMaterial { get; init; }

    /// <summary>Gets the rig-local anchors for night eye-glow and the elite crown.</summary>
    public RigMarkers Markers { get; init; } = RigMarkers.Empty;

    /// <summary>Gets the lights the creature carries on its body (<c>lights</c>); empty when unset.</summary>
    public CompiledRigLight[] Lights { get; init; } = [];

    /// <summary>Available animation clip names.</summary>
    internal IEnumerable<string> ClipNames => _animations.Keys;

    /// <summary>
    /// Looks up a compiled clip by name (case-insensitive).
    /// </summary>
    /// <param name="clipName">Clip name.</param>
    /// <param name="animation">The clip when found.</param>
    /// <returns><see langword="true"/> if the rig has the clip.</returns>
    public bool TryGetAnimation(string clipName, [NotNullWhen(true)] out CompiledVectorAnimation? animation) =>
        _animations.TryGetValue(clipName, out animation);

    /// <summary>Looks up <paramref name="clipName"/>, or <paramref name="fallbackClipName"/> when the rig lacks it.</summary>
    /// <param name="clipName">Preferred clip.</param>
    /// <param name="fallbackClipName">Fallback clip.</param>
    /// <param name="animation">The resolved clip.</param>
    /// <returns><see langword="true"/> when either clip exists.</returns>
    public bool TryResolveClip(string clipName, string fallbackClipName, [NotNullWhen(true)] out CompiledVectorAnimation? animation) =>
        _animations.TryGetValue(clipName, out animation) || _animations.TryGetValue(fallbackClipName, out animation);

    /// <summary>
    /// Evaluates interpolated bone transforms into caller-provided <paramref name="outBones"/> (<c>stackalloc</c>) with zero allocations.
    /// </summary>
    public void EvaluatePose(
        string clipName,
        string fallbackClipName,
        float timeOrNormalizedProgress,
        bool isNormalized,
        Span<BonePose> outBones)
    {
        if (!this.TryResolveClip(clipName, fallbackClipName, out CompiledVectorAnimation? anim))
        {
            for (int b = 0; b < outBones.Length; b++)
            {
                outBones[b] = BonePose.Identity;
            }

            return;
        }

        SampleClip(anim, timeOrNormalizedProgress, isNormalized, outBones);
    }

    /// <summary>Samples <paramref name="anim"/> into <paramref name="outBones"/> with zero allocations.</summary>
    /// <param name="anim">Clip.</param>
    /// <param name="timeOrNormalizedProgress">Seconds, or normalized progress when <paramref name="isNormalized"/>.</param>
    /// <param name="isNormalized">Whether the time is normalized.</param>
    /// <param name="outBones">Pose output, indexed by <see cref="VectorBoneId"/>.</param>
    public static void SampleClip(CompiledVectorAnimation anim, float timeOrNormalizedProgress, bool isNormalized, Span<BonePose> outBones)
    {
        ArgumentNullException.ThrowIfNull(anim);
        for (int b = 0; b < outBones.Length; b++)
        {
            outBones[b] = BonePose.Identity;
        }

        if (anim.Keyframes.Length == 0)
        {
            return;
        }

        float normT = NormalizedTime(anim, timeOrNormalizedProgress, isNormalized);
        CompiledKeyframe[] kfs = anim.Keyframes;
        if (kfs.Length == 1 || normT <= kfs[0].Time)
        {
            kfs[0].Bones.AsSpan(0, Math.Min(outBones.Length, kfs[0].Bones.Length)).CopyTo(outBones);
            return;
        }

        CompiledKeyframe last = kfs[^1];
        if (normT >= last.Time)
        {
            last.Bones.AsSpan(0, Math.Min(outBones.Length, last.Bones.Length)).CopyTo(outBones);
            return;
        }

        for (int i = 0; i < kfs.Length - 1; i++)
        {
            CompiledKeyframe a = kfs[i];
            CompiledKeyframe b = kfs[i + 1];
            if (normT >= a.Time && normT <= b.Time)
            {
                float span = MathF.Max(0.0001f, b.Time - a.Time);
                float linearAlpha = Math.Clamp((normT - a.Time) / span, 0f, 1f);
                // Per-key easing (default smoothstep, which keeps breathing and limb reversal soft).
                float alpha = KeyframeEasing.Apply(a.Ease, linearAlpha);
                int count = Math.Min(outBones.Length, (int)VectorBoneId.Count);
                for (int boneIdx = 0; boneIdx < count; boneIdx++)
                {
                    outBones[boneIdx] = Lerp(a.Bones[boneIdx], b.Bones[boneIdx], alpha);
                }

                return;
            }
        }
    }

    /// <summary>Gets the normalized <c>[0..1]</c> clip time for a time in seconds or a normalized progress.</summary>
    /// <param name="anim">Clip.</param>
    /// <param name="timeOrNormalizedProgress">Seconds, or normalized progress when <paramref name="isNormalized"/>.</param>
    /// <param name="isNormalized">Whether the time is normalized.</param>
    /// <returns>Normalized clip time.</returns>
    public static float NormalizedTime(CompiledVectorAnimation anim, float timeOrNormalizedProgress, bool isNormalized)
    {
        ArgumentNullException.ThrowIfNull(anim);
        if (isNormalized)
        {
            return Math.Clamp(timeOrNormalizedProgress, 0f, 1f);
        }

        if (anim.Loop)
        {
            float m = timeOrNormalizedProgress % anim.Duration;
            if (m < 0f)
            {
                m += anim.Duration;
            }

            return m / anim.Duration;
        }

        return Math.Clamp(timeOrNormalizedProgress / anim.Duration, 0f, 1f);
    }

    /// <summary>
    /// Cross-fades <paramref name="from"/> into <paramref name="bones"/> in place: weight 1 gives <paramref name="from"/>,
    /// weight 0 leaves <paramref name="bones"/> unchanged.
    /// </summary>
    /// <param name="bones">Current pose, overwritten with the blend.</param>
    /// <param name="from">Previous pose.</param>
    /// <param name="fromWeight">Weight of the previous pose <c>[0..1]</c>.</param>
    public static void BlendFrom(Span<BonePose> bones, ReadOnlySpan<BonePose> from, float fromWeight)
    {
        float w = Math.Clamp(fromWeight, 0f, 1f);
        int count = Math.Min(bones.Length, from.Length);
        for (int i = 0; i < count; i++)
        {
            float tilt = bones[i].TiltRadians;
            bones[i] = Lerp(bones[i], from[i], w);
            bones[i].TiltRadians = tilt;
        }
    }

    /// <summary>
    /// Adds <paramref name="additive"/> (a delta pose: offsets and rotation add, scales multiply around 1) to
    /// <paramref name="bones"/> at <paramref name="weight"/>; weight 0 leaves the pose unchanged.
    /// </summary>
    /// <param name="bones">Pose, changed in place.</param>
    /// <param name="additive">Delta pose.</param>
    /// <param name="weight">Layer weight.</param>
    public static void ApplyAdditive(Span<BonePose> bones, ReadOnlySpan<BonePose> additive, float weight)
    {
        if (weight == 0f)
        {
            return;
        }

        int count = Math.Min(bones.Length, additive.Length);
        for (int i = 0; i < count; i++)
        {
            ref BonePose b = ref bones[i];
            BonePose a = additive[i];
            b.Dx += a.Dx * weight;
            b.Dy += a.Dy * weight;
            b.RotRad += a.RotRad * weight;
            b.ScaleX *= 1f + ((a.ScaleX - 1f) * weight);
            b.ScaleY *= 1f + ((a.ScaleY - 1f) * weight);
        }
    }

    private static BonePose Lerp(in BonePose a, in BonePose b, float t) => new()
    {
        Dx = a.Dx + ((b.Dx - a.Dx) * t),
        Dy = a.Dy + ((b.Dy - a.Dy) * t),
        RotRad = a.RotRad + ((b.RotRad - a.RotRad) * t),
        ScaleX = a.ScaleX + ((b.ScaleX - a.ScaleX) * t),
        ScaleY = a.ScaleY + ((b.ScaleY - a.ScaleY) * t),
    };

    private static Vector4 ComputePortraitBounds(CompiledVectorShape[] shapes, VectorFacingFilter targetFacing, float designHeight)
    {
        bool isSouth = targetFacing == VectorFacingFilter.South;
        bool isSide = targetFacing == VectorFacingFilter.Side;
        bool isNorth = targetFacing == VectorFacingFilter.North;

        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;

        for (int i = 0; i < shapes.Length; i++)
        {
            ref readonly CompiledVectorShape s = ref shapes[i];
            if (s.Bone == VectorBoneId.Root && s.P0.Y >= -3f)
            {
                continue;
            }

            bool visible = s.Facing switch
            {
                VectorFacingFilter.South => isSouth,
                VectorFacingFilter.Side => isSide,
                VectorFacingFilter.North => isNorth,
                VectorFacingFilter.NotNorth => !isNorth,
                VectorFacingFilter.Any or _ => true,
            };
            if (!visible)
            {
                continue;
            }

            switch (s.Kind)
            {
                case VectorShapeKind.Ellipse:
                    minX = MathF.Min(minX, s.P0.X - s.P1.X);
                    maxX = MathF.Max(maxX, s.P0.X + s.P1.X);
                    minY = MathF.Min(minY, s.P0.Y - s.P1.Y);
                    maxY = MathF.Max(maxY, s.P0.Y + s.P1.Y);
                    break;

                case VectorShapeKind.Rect:
                    minX = MathF.Min(minX, s.P0.X);
                    maxX = MathF.Max(maxX, s.P0.X + s.P1.X);
                    minY = MathF.Min(minY, s.P0.Y);
                    maxY = MathF.Max(maxY, s.P0.Y + s.P1.Y);
                    break;

                case VectorShapeKind.Capsule:
                case VectorShapeKind.Line:
                    float half = s.Thickness * 0.5f;
                    minX = MathF.Min(minX, MathF.Min(s.P0.X, s.P1.X) - half);
                    maxX = MathF.Max(maxX, MathF.Max(s.P0.X, s.P1.X) + half);
                    minY = MathF.Min(minY, MathF.Min(s.P0.Y, s.P1.Y) - half);
                    maxY = MathF.Max(maxY, MathF.Max(s.P0.Y, s.P1.Y) + half);
                    break;

                case VectorShapeKind.Polygon:
                    if (s.PolygonPoints is not null)
                    {
                        for (int v = 0; v < s.PolygonPoints.Length; v++)
                        {
                            minX = MathF.Min(minX, s.PolygonPoints[v].X);
                            maxX = MathF.Max(maxX, s.PolygonPoints[v].X);
                            minY = MathF.Min(minY, s.PolygonPoints[v].Y);
                            maxY = MathF.Max(maxY, s.PolygonPoints[v].Y);
                        }
                    }

                    break;

                case VectorShapeKind.Ring:
                    minX = MathF.Min(minX, s.P0.X - s.P1.X);
                    maxX = MathF.Max(maxX, s.P0.X + s.P1.X);
                    minY = MathF.Min(minY, s.P0.Y - s.P1.Y);
                    maxY = MathF.Max(maxY, s.P0.Y + s.P1.Y);
                    break;

                default:
                    break;
            }
        }

        if (minX > maxX || minY > maxY)
        {
            return new Vector4(-10f, -designHeight, 10f, 0f);
        }

        return new Vector4(minX, minY, maxX, maxY);
    }
}
