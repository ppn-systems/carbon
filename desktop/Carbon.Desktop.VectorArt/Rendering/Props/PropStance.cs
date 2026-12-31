// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Desktop.VectorArt.Rendering.Props;

/// <summary>
/// How a prop stands: its number from its place, which palette and way round it is, its size, its foot, its lean and where
/// its crown hangs. Made once for each draw or question; the static members answer what lies where on a prop.
/// </summary>
internal readonly struct PropStance
{
    /// <summary>Drawn size of a young tree relative to the mature tree on the same tile (ADR-040 growth stage).</summary>
    public const float YoungTreeScale = 0.6f;

    // Lean of a prop about to give way: none when whole, six degrees at no health.
    private const float FullLeanRadians = 6f * MathF.PI / 180f;

    private readonly CompiledPropArt _art;
    private readonly Vector2 _position;

    private PropStance(in MapProp prop, CompiledPropArt art)
    {
        _art = art;
        _position = prop.WorldPosition;
        this.Seed = SeedOf(in prop);
        this.Variant = art.SelectVariantIndex(this.Seed, out _);
        this.Body = art.BodyOf(this.Seed);
        this.Scale = StageScale(in prop) * RadiusOf(in prop, art) / art.DesignRadius;
        this.Mirrored = art.AllowMirror && ((this.Seed >> 5) & 1u) != 0;
        this.Foot = new Vector2(prop.WorldPositionX, prop.WorldPositionY + (this.Body.Foot * this.Scale));
        this.Lean = LeanOf(in prop);
        this.CrownScale = this.Scale * CanopyScale(this.Seed);
    }

    /// <summary>Gets the number this prop keeps from its place and kind.</summary>
    public uint Seed { get; }

    /// <summary>Gets the palette variant.</summary>
    public int Variant { get; }

    /// <summary>Gets the ground body it shows.</summary>
    public PropBody Body { get; }

    /// <summary>Gets the size of its trunk.</summary>
    public float Scale { get; }

    /// <summary>Gets whether it is drawn mirrored.</summary>
    public bool Mirrored { get; }

    /// <summary>Gets the horizontal scale of its trunk; negative mirrors.</summary>
    public float ScaleX => this.Mirrored ? -this.Scale : this.Scale;

    /// <summary>Gets where it meets the ground.</summary>
    public Vector2 Foot { get; }

    /// <summary>Gets the lean its damage gives it, in radians.</summary>
    public float Lean { get; }

    /// <summary>Gets the size of its crown.</summary>
    public float CrownScale { get; }

    /// <summary>Gets the horizontal scale of its crown; negative mirrors.</summary>
    public float CrownScaleX => this.Mirrored ? -this.CrownScale : this.CrownScale;

    /// <summary>Gets the crown's shapes in its palette; the art has a canopy.</summary>
    public CompiledVectorShape[] Crown => _art.CanopyCrowns[_art.SelectCrownIndex(this.Seed)][this.Variant];

    /// <summary>Gets how a prop of full art stands.</summary>
    public static PropStance Of(in MapProp prop, CompiledPropArt art) => new(in prop, art);

    /// <summary>
    /// Returns where the crown's art hangs, standing: by its own small lean, and by its anchor when it is scaled unlike
    /// the trunk.
    /// </summary>
    public Vector2 CrownHang()
    {
        Vector2 anchor = new(this.Mirrored ? -_art.CrownAnchor.X : _art.CrownAnchor.X, _art.CrownAnchor.Y);
        Vector2 offset = new Vector2((VectorArtHash.Hash01(this.Seed, 1) - 0.5f) * 6f * this.CrownScale, 0f) + (anchor * (this.Scale - this.CrownScale));
        return _position + offset;
    }

    /// <summary>Returns where a point of the standing prop is once the whole of it is pressed and turned about its foot.</summary>
    public Vector2 AboutFoot(Vector2 point, float radians, float scaleY) =>
        this.Foot + RigTilt.Rotate((point - this.Foot) * new Vector2(1f, scaleY), radians);

    /// <summary>Gets the number <paramref name="prop"/> keeps from its place and kind.</summary>
    public static uint SeedOf(in MapProp prop)
    {
        uint x = BitConverter.SingleToUInt32Bits(prop.WorldPositionX);
        uint y = BitConverter.SingleToUInt32Bits(prop.WorldPositionY);
        uint h = (x * 0x9E3779B1u) ^ (y * 0x85EBCA77u) ^ ((uint)prop.Type * 0xC2B2AE3Du);
        h ^= h >> 15;
        h *= 0x2C1B3C6Du;
        h ^= h >> 12;
        return h;
    }

    /// <summary>Gets what is left of a prop's health, 0 to 1.</summary>
    public static float HealthOf(in MapProp prop) =>
        prop.Destructibility.IsDestructible ? Math.Clamp(prop.Destructibility.HealthPercentage, 0f, 1f) : 1f;

    /// <summary>
    /// Gets the lean of a damaged prop, in radians: more the less it has left, to a side that is its own. Trunk and crown
    /// lean by it about the same foot.
    /// </summary>
    public static float LeanOf(in MapProp prop)
    {
        float health = HealthOf(in prop);
        return health < 0.99f ? (1f - health) * ((SeedOf(in prop) & 1u) == 0 ? FullLeanRadians : -FullLeanRadians) : 0f;
    }

    /// <summary>
    /// Gets how large this tree's crown is drawn (0.86, 1 or 1.14), by where it stands. It changes the drawn crown, the box
    /// it fades by and the shade under it; the trunk and the collision stay.
    /// </summary>
    public static float CanopyScaleOf(in MapProp prop) => CanopyScale(SeedOf(in prop));

    /// <summary>Gets the brightness of this tree's crown, 0.90 to 1.08, by where it stands.</summary>
    public static float CanopyTintOf(in MapProp prop) => 0.90f + (0.18f * VectorArtHash.Hash01(SeedOf(in prop), 403));

    /// <summary>
    /// Gets the shapes of a standing prop or a stump and where they hang, for what lies on its upper edge. Lean and sway
    /// are not in it; a sapling has none.
    /// </summary>
    public static bool TryGetBodyDrawing(
        in MapProp prop, IVectorArtLibrary? art, out CompiledVectorShape[] shapes, out Vector2 origin, out Vector2 scale)
    {
        if (prop.GrowthStage == TreeGrowthStage.Stump)
        {
            return TryGetRemnantDrawing(in prop, art, out shapes, out origin, out scale);
        }

        shapes = [];
        origin = prop.WorldPosition;
        scale = default;
        if (prop.GrowthStage == TreeGrowthStage.Sapling || art is null || !art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt))
        {
            return false;
        }

        PropStance stance = Of(in prop, propArt);
        shapes = stance.Body.Shapes;
        scale = new Vector2(stance.ScaleX, stance.Scale);
        return true;
    }

    /// <summary>Gets the shapes of what is left of a prop and where they hang.</summary>
    public static bool TryGetRemnantDrawing(
        in MapProp prop, IVectorArtLibrary? art, out CompiledVectorShape[] shapes, out Vector2 origin, out Vector2 scale)
    {
        shapes = [];
        origin = prop.WorldPosition;
        scale = default;
        if (art is null || !art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt) || propArt.RemnantVariants.Length == 0)
        {
            return false;
        }

        uint h = SeedOf(in prop);
        shapes = propArt.RemnantVariants[Math.Min(propArt.SelectVariantIndex(h, out _), propArt.RemnantVariants.Length - 1)];
        float size = Math.Clamp(RadiusOf(in prop, propArt) / propArt.DesignRadius, 0.75f, 1.35f);
        scale = new Vector2(propArt.AllowMirror && ((h >> 5) & 1u) != 0 ? -size : size, size);
        return true;
    }

    /// <summary>Gets the shapes of a tree's crown and where they hang, sway aside.</summary>
    public static bool TryGetCrownDrawing(
        in MapProp prop, IVectorArtLibrary? art, out CompiledVectorShape[] shapes, out Vector2 origin, out Vector2 scale)
    {
        shapes = [];
        origin = prop.WorldPosition;
        scale = default;
        if (art is null || !art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt) || !propArt.HasCanopy)
        {
            return false;
        }

        PropStance stance = Of(in prop, propArt);
        shapes = stance.Crown;
        origin = stance.AboutFoot(stance.CrownHang(), stance.Lean, 1f);
        scale = new Vector2(stance.CrownScaleX, stance.CrownScale);
        return true;
    }

    /// <summary>Gets the box in world units the crown of <paramref name="prop"/> is drawn in, sway aside.</summary>
    public static RectangleF CrownBox(in MapProp prop, IVectorArtLibrary? art)
    {
        if (art is null || !art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt) || !propArt.HasCanopy)
        {
            return default;
        }

        PropStance stance = Of(in prop, propArt);
        return stance.BoxOf(stance.Crown, 0, stance.CrownHang(), new Vector2(stance.CrownScaleX, stance.CrownScale));
    }

    /// <summary>Gets the box in world units the trunk of <paramref name="prop"/> is drawn in, its shadow aside.</summary>
    public static RectangleF TrunkBox(in MapProp prop, IVectorArtLibrary? art)
    {
        if (art is null || !art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt))
        {
            return default;
        }

        PropStance stance = Of(in prop, propArt);
        return stance.BoxOf(stance.Body.Shapes, stance.Body.FirstSolid, prop.WorldPosition, new Vector2(stance.ScaleX, stance.Scale));
    }

    // The box of shapes hung at an origin, then leaned about the foot as they are drawn.
    private RectangleF BoxOf(CompiledVectorShape[] shapes, int first, Vector2 origin, Vector2 scale)
    {
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        for (int i = first; i < shapes.Length; i++)
        {
            shapes[i].Grow(ref min, ref max);
        }

        if (min.X > max.X)
        {
            return default;
        }

        Vector2 low = new(float.MaxValue);
        Vector2 high = new(float.MinValue);
        ReadOnlySpan<Vector2> corners = [min, new Vector2(max.X, min.Y), max, new Vector2(min.X, max.Y)];
        foreach (Vector2 corner in corners)
        {
            Vector2 at = this.AboutFoot(origin + new Vector2(corner.X * scale.X, corner.Y * scale.Y), this.Lean, 1f);
            low = Vector2.Min(low, at);
            high = Vector2.Max(high, at);
        }

        return new RectangleF(low.X, low.Y, high.X - low.X, high.Y - low.Y);
    }

    private static float CanopyScale(uint seed)
    {
        uint size = (seed >> 17) % 3u;
        return size == 0u ? 0.86f : size == 1u ? 1f : 1.14f;
    }

    private static float RadiusOf(in MapProp prop, CompiledPropArt art) => prop.Radius > 0.1f ? prop.Radius : art.DesignRadius;

    private static float StageScale(in MapProp prop) => prop.GrowthStage == TreeGrowthStage.Young ? YoungTreeScale : 1f;
}
