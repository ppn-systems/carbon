// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.VectorArt;

/// <summary>
/// Pre-compiled declarative vector artwork for a natural world prop (<c>props/*.cvg.json</c>),
/// with all palette variants pre-baked at load time for zero-allocation rendering.
/// </summary>
public sealed class CompiledPropArt
{
    private readonly PropBody[][] _bodies;

    /// <summary>Initializes a compiled prop vector blueprint.</summary>
    public CompiledPropArt(
        byte propType,
        string id,
        string displayName,
        float designRadius,
        bool hasCanopy,
        bool allowMirror,
        bool isWoody,
        bool isIcy,
        float rareLastVariantChance,
        CompiledPropLight? light,
        CompiledVectorShape[][][] groundBodies,
        CompiledVectorShape[][][] canopyCrowns,
        CompiledVectorShape[][] remnantVariants,
        Vector2 crownAnchor)
    {
        ArgumentNullException.ThrowIfNull(groundBodies);
        this.PropType = propType;
        this.Id = id;
        this.DisplayName = displayName;
        this.DesignRadius = MathF.Max(1f, designRadius);
        this.HasCanopy = hasCanopy;
        this.AllowMirror = allowMirror;
        this.IsWoody = isWoody;
        this.IsIcy = isIcy;
        this.RareLastVariantChance = Math.Clamp(rareLastVariantChance, 0f, 1f);
        this.Light = light;
        this.GroundBodies = groundBodies;
        this.CanopyCrowns = canopyCrowns;
        this.RemnantVariants = remnantVariants;
        this.CrownAnchor = crownAnchor;
        _bodies = Measure(groundBodies);
    }

    /// <summary>Numeric prop type matching <c>MapPropKind</c>.</summary>
    public byte PropType { get; }

    /// <summary>Canonical blueprint identifier.</summary>
    public string Id { get; }

    /// <summary>Human-readable display name.</summary>
    public string DisplayName { get; }

    /// <summary>Nominal design-space radius used to scale instances accurately to runtime radius.</summary>
    public float DesignRadius { get; }

    /// <summary>Whether the prop renders an overhead canopy layer above actors.</summary>
    public bool HasCanopy { get; }

    /// <summary>Whether instances may mirror horizontally from their coordinate hash.</summary>
    public bool AllowMirror { get; }

    /// <summary>Whether the prop displays timber axe-notch damage and stumps when harvested.</summary>
    public bool IsWoody { get; }

    /// <summary>Whether the prop renders icy crystal fracture highlights when mined.</summary>
    public bool IsIcy { get; }

    /// <summary>Probability <c>[0..1]</c> of selecting the final palette variant when <see cref="Light"/> marks <see cref="CompiledPropLight.RareOnly"/>.</summary>
    public float RareLastVariantChance { get; }

    /// <summary>Optional nocturnal additive light source.</summary>
    public CompiledPropLight? Light { get; }

    /// <summary>Pre-baked ground/trunk primitive arrays indexed by body shape, then by palette variant.</summary>
    public CompiledVectorShape[][][] GroundBodies { get; }

    /// <summary>Pre-baked canopy primitive arrays indexed by crown shape, then by palette variant.</summary>
    public CompiledVectorShape[][][] CanopyCrowns { get; }

    /// <summary>Pre-baked destroyed remnant primitive arrays indexed by palette variant.</summary>
    public CompiledVectorShape[][] RemnantVariants { get; }

    /// <summary>Where the crown meets its trunk, in design units.</summary>
    public Vector2 CrownAnchor { get; }

    /// <summary>Deterministically picks the crown shape of an instance hash (0 when there is only one).</summary>
    public int SelectCrownIndex(uint hash) =>
        this.CanopyCrowns.Length <= 1 ? 0 : (int)(VectorArtHash.Hash01(hash, 402) * this.CanopyCrowns.Length) % this.CanopyCrowns.Length;

    /// <summary>Deterministically picks the body shape of an instance hash (0 when there is only one).</summary>
    public int SelectBodyIndex(uint hash) =>
        this.GroundBodies.Length <= 1 ? 0 : (int)(VectorArtHash.Hash01(hash, 404) * this.GroundBodies.Length) % this.GroundBodies.Length;

    /// <summary>Gets the ground body of an instance: its shapes in its palette, with its foot and shadow.</summary>
    /// <param name="hash">The instance hash.</param>
    internal PropBody BodyOf(uint hash) => _bodies[this.SelectBodyIndex(hash)][this.SelectVariantIndex(hash, out _)];

    private static PropBody[][] Measure(CompiledVectorShape[][][] bodies)
    {
        PropBody[][] measured = new PropBody[bodies.Length][];
        for (int body = 0; body < bodies.Length; body++)
        {
            measured[body] = new PropBody[bodies[body].Length];
            for (int variant = 0; variant < bodies[body].Length; variant++)
            {
                measured[body][variant] = PropBody.Measure(bodies[body][variant]);
            }
        }

        return measured;
    }

    /// <summary>Deterministically picks a palette variant index for an instance hash in <c>O(1)</c>.</summary>
    public int SelectVariantIndex(uint hash, out bool isRareVariant)
    {
        int count = this.GroundBodies[0].Length;
        if (count <= 1)
        {
            isRareVariant = count == 1 && this.Light is { RareOnly: true };
            return 0;
        }

        if (this.Light is { RareOnly: true } && this.RareLastVariantChance > 0f)
        {
            float roll = VectorArtHash.Hash01(hash, 401);
            if (roll < this.RareLastVariantChance)
            {
                isRareVariant = true;
                return count - 1;
            }

            isRareVariant = false;
            int commonCount = count - 1;
            return (int)((hash >> 8) % (uint)commonCount);
        }

        isRareVariant = false;
        return (int)((hash >> 8) % (uint)count);
    }
}
