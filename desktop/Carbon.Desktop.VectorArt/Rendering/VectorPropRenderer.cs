// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Desktop.VectorArt.Compilation;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>
/// Zero-allocation runtime renderer for external <c>props/*.cvg.json</c> blueprints,
/// handling deterministic per-coordinate palette/mirror variation, tree wind sway,
/// hit-flash feedback, progressive harvesting cracks/notches, and nocturnal prop lights.
/// </summary>
internal static class VectorPropRenderer
{
    /// <summary>Drawn size of a young tree relative to the mature tree on the same tile (ADR-040 growth stage).</summary>
    public const float YoungTreeScale = 0.6f;

    // Lean of a prop about to give way: none when whole, six degrees at no health.
    private const float FullLeanRadians = 6f * MathF.PI / 180f;
    private const float CellUnits = 1.5f;

    // The notch of an axe in whole cells, (into the trunk, down), for three quarters, half and a quarter of the health.
    private static readonly (int In, int Down)[][] s_notches =
    [
        [(0, 0), (0, 1), (1, 0)],
        [(0, -1), (0, 0), (0, 1), (1, 0), (1, 1), (2, 0)],
        [(0, -2), (0, -1), (0, 0), (0, 1), (0, 2), (1, -1), (1, 0), (1, 1), (2, 0), (2, 1), (3, 0)],
    ];

    // The cracks of a rock in whole cells from its middle: each stage adds to the one before.
    private static readonly (int X, int Y)[] s_cracks =
    [
        (0, -4), (0, -3), (1, -2), (1, -1),
        (2, 0), (2, 1), (-1, -1), (-2, 0), (-3, 0),
        (-4, 1), (-4, 2), (3, -2), (4, -2), (0, 0), (0, 1), (1, 2), (1, 3),
    ];

    private static readonly int[] s_crackCells = [4, 9, 17];
    private static readonly (int X, int Y)[] s_shine = [(-3, -4), (2, -5), (4, -2)];

    public static void DrawGround(
        GeometryBatch batch,
        in MapProp prop,
        IVectorArtLibrary? art,
        Vector2 shakeOffset = default,
        float hitFlash = 0f,
        float swayX = 0f,
        bool underCanopyShade = false,
        float scaleY = 1f,
        float shine = 0f,
        byte alpha = 255)
    {
        if (art is null)
        {
            return;
        }

        // ADR-040: a stump draws the tree's remnant, a sapling the shared sapling art; a young tree is a smaller tree.
        if (prop.GrowthStage == TreeGrowthStage.Sapling)
        {
            if (art.TryGetTreeSapling(out CompiledPropArt? saplingArt))
            {
                DrawShapes(batch, in prop, saplingArt, saplingArt.GroundVariants, 1f, shakeOffset, hitFlash);
            }

            return;
        }

        if (!art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt))
        {
            return;
        }

        if (prop.GrowthStage == TreeGrowthStage.Stump)
        {
            DrawShapes(batch, in prop, propArt, propArt.RemnantVariants, RemnantScale(in prop, propArt), shakeOffset, hitFlash);
            return;
        }

        uint h = Seed(in prop);
        int variantIdx = propArt.SelectVariantIndex(h, out _);
        CompiledVectorShape[] shapes = propArt.GroundVariants[variantIdx];

        float scale = StageScale(in prop) * (prop.Radius > 0.1f ? prop.Radius : propArt.DesignRadius) / propArt.DesignRadius;
        bool mirror = propArt.AllowMirror && ((h >> 5) & 1u) != 0;
        float sx = mirror ? -scale : scale;
        float sy = scale * scaleY;

        float leanRad = (VectorArtHash.Hash01(h, 1) - 0.5f) * 0.08f;

        // Trampled low vegetation (FoliageTrample) leans about its base: the top moves by swayX, the roots stay put.
        // Trees, rocks and structures ignore swayX (caller passes 0); with swayX == 0 the lean is bit-identical to the untrampled draw.
        if (swayX != 0f)
        {
            leanRad += swayX / MathF.Max(prop.Radius * 2f, 4f);
        }

        BonePose pose = new()
        {
            Dx = 0f,
            Dy = 0f,
            RotRad = leanRad,

            // Tilt turns after mirroring, so trunk and crown go to the same side whichever way the art faces.
            TiltRadians = DamageLean(in prop),
            ScaleX = 1f,
            ScaleY = 1f,
        };

        // Damaged, it leans about its foot, as its crown does; struck, a bush is pressed down to it.
        Vector2 foot = new(prop.WorldPositionX, prop.WorldPositionY + (BaseOf(shapes) * scale));
        Vector2 origin = AboutFoot(foot, prop.WorldPosition, DamageLean(in prop), scaleY) + shakeOffset;

        // A tree standing on its canopy shade needs no oval of its own under the trunk.
        int first = underCanopyShade && prop.HasCanopy && IsContactShadow(shapes) ? 1 : 0;
        for (int i = first; i < shapes.Length; i++)
        {
            RigShapePainter.DrawShapeAt(batch, in shapes[i], in pose, origin, sx, sy, hitFlash, alpha);
        }

        DamageMarks marks = new(origin, 0f, SnappedCell(batch.MinLineThickness, scale), alpha);
        DrawDamage(batch, in prop, propArt, in marks, scale, (leanRad + DamageLean(in prop)) * 26f);
        if (shine > 0f && prop.Category == PropCategory.Mineral)
        {
            DrawShine(batch, in marks, shine);
        }
    }

    // The axe notch of a tree or the cracks of a rock, as far as it is worn.
    private static void DrawDamage(GeometryBatch batch, in MapProp prop, CompiledPropArt propArt, in DamageMarks marks, float scale, float leanOffset)
    {
        int stage = DamageStage(in prop);
        if (stage == 0)
        {
            return;
        }

        uint h = Seed(in prop);
        if (propArt.IsWoody)
        {
            DrawAxeNotch(batch, in marks, 10f * scale, leanOffset, stage, h);
        }
        else if (prop.Category == PropCategory.Mineral)
        {
            DrawRockCracks(batch, in marks, stage, h, propArt.IsIcy);
        }
    }

    /// <summary>
    /// Gets the lean of a damaged prop, in radians: more the less it has left, to a side that is its own. Trunk and crown
    /// lean by it about the same foot.
    /// </summary>
    public static float DamageLean(in MapProp prop)
    {
        float health = HealthOf(in prop);
        return health < 0.99f ? (1f - health) * ((Seed(in prop) & 1u) == 0 ? FullLeanRadians : -FullLeanRadians) : 0f;
    }

    /// <summary>Gets how much damage is painted on a prop: 0 to 3, at three quarters, half and a quarter of its health.</summary>
    public static int DamageStage(in MapProp prop)
    {
        float health = HealthOf(in prop);
        return health <= 0.25f ? 3 : health <= 0.5f ? 2 : health <= 0.75f ? 1 : 0;
    }

    /// <summary>
    /// Draws a prop that is leaving: trunk and crown turned about the foot by <paramref name="radians"/> (positive to the
    /// right), pressed by <paramref name="scaleY"/> and faded by <paramref name="alpha"/>. It keeps the notch or cracks it
    /// had and the flash of the blow; its contact shadow stays flat on the ground.
    /// </summary>
    public static void DrawFalling(GeometryBatch batch, in MapProp prop, IVectorArtLibrary? art, float radians, float scaleY, byte alpha, float hitFlash = 0f)
    {
        if (art is null || !art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt))
        {
            return;
        }

        uint h = Seed(in prop);
        int variant = propArt.SelectVariantIndex(h, out _);
        bool mirror = propArt.AllowMirror && ((h >> 5) & 1u) != 0;
        float scale = StageScale(in prop) * (prop.Radius > 0.1f ? prop.Radius : propArt.DesignRadius) / propArt.DesignRadius;
        BonePose pose = BonePose.Identity;
        pose.TiltRadians = radians;
        CompiledVectorShape[] ground = propArt.GroundVariants[variant];
        Vector2 foot = new(prop.WorldPositionX, prop.WorldPositionY + (BaseOf(ground) * scale));

        // The shadow under it does not turn with it.
        int first = IsContactShadow(ground) ? 1 : 0;
        if (first == 1)
        {
            BonePose flat = BonePose.Identity;
            RigShapePainter.DrawShapeAt(batch, in ground[0], in flat, prop.WorldPosition, mirror ? -scale : scale, scale, 0f, alpha);
        }

        Vector2 body = AboutFoot(foot, prop.WorldPosition, radians, scaleY);
        for (int i = first; i < ground.Length; i++)
        {
            RigShapePainter.DrawShapeAt(batch, in ground[i], in pose, body, mirror ? -scale : scale, scale * scaleY, hitFlash, alpha);
        }

        DamageMarks marks = new(body, radians, SnappedCell(batch.MinLineThickness, scale), alpha);
        DrawDamage(batch, in prop, propArt, in marks, scale, 0f);

        if (!propArt.HasCanopy || !prop.IsFullStage)
        {
            return;
        }

        CompiledVectorShape[] crown = propArt.CanopyCrowns[propArt.SelectCrownIndex(h)][variant];
        float crownScale = scale * CanopyScale(in prop);
        Vector2 origin = AboutFoot(foot, prop.WorldPosition + CrownOffset(in prop, propArt, scale, crownScale, mirror), radians, scaleY);
        float tint = CanopyTint(in prop);
        for (int i = 0; i < crown.Length; i++)
        {
            CompiledVectorShape tinted = Tinted(in crown[i], tint);
            RigShapePainter.DrawShapeAt(batch, in tinted, in pose, origin, mirror ? -crownScale : crownScale, crownScale * scaleY, 0f, alpha);
        }
    }

    public static void DrawCanopy(
        GeometryBatch batch,
        in MapProp prop,
        IVectorArtLibrary? art,
        byte alpha,
        float swayX = 0f)
    {
        if (art is null || !art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt) || !propArt.HasCanopy)
        {
            return;
        }

        uint h = Seed(in prop);
        int variantIdx = propArt.SelectVariantIndex(h, out _);
        CompiledVectorShape[] shapes = propArt.CanopyCrowns[propArt.SelectCrownIndex(h)][variantIdx];

        float trunkScale = StageScale(in prop) * (prop.Radius > 0.1f ? prop.Radius : propArt.DesignRadius) / propArt.DesignRadius;
        float scale = trunkScale * CanopyScale(in prop);
        float tint = CanopyTint(in prop);
        bool mirror = propArt.AllowMirror && ((h >> 5) & 1u) != 0;
        float sx = mirror ? -scale : scale;
        float sy = scale;
        float lean = DamageLean(in prop);
        BonePose pose = BonePose.Identity;
        pose.TiltRadians = lean;
        int variant = propArt.SelectVariantIndex(h, out _);
        Vector2 foot = new(prop.WorldPositionX, prop.WorldPositionY + (BaseOf(propArt.GroundVariants[variant]) * trunkScale));
        Vector2 origin = AboutFoot(foot, prop.WorldPosition + CrownOffset(in prop, propArt, trunkScale, scale, mirror), lean, 1f) + new Vector2(swayX, 0f);
        origin = SnapToArtPixel(origin, batch.MinLineThickness);
        for (int i = 0; i < shapes.Length; i++)
        {
            CompiledVectorShape tinted = Tinted(in shapes[i], tint);
            RigShapePainter.DrawShapeAt(batch, in tinted, in pose, origin, sx, sy, hitFlash: 0f, alpha: alpha);
        }
    }

    /// <summary>Gets the box in world units the crown of <paramref name="prop"/> is drawn in, sway aside.</summary>
    public static RectangleF CrownBox(in MapProp prop, IVectorArtLibrary? art)
    {
        if (art is null || !art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt) || !propArt.HasCanopy)
        {
            return default;
        }

        uint h = Seed(in prop);
        CompiledVectorShape[] shapes = propArt.CanopyCrowns[propArt.SelectCrownIndex(h)][propArt.SelectVariantIndex(h, out _)];
        float trunkScale = StageScale(in prop) * (prop.Radius > 0.1f ? prop.Radius : propArt.DesignRadius) / propArt.DesignRadius;
        float scale = trunkScale * CanopyScale(in prop);
        bool mirror = propArt.AllowMirror && ((h >> 5) & 1u) != 0;
        Vector2 origin = prop.WorldPosition + CrownOffset(in prop, propArt, trunkScale, scale, mirror);
        return BoxOf(shapes, 0, origin, mirror ? -scale : scale, scale);
    }

    /// <summary>Gets the box in world units the trunk of <paramref name="prop"/> is drawn in, its shadow aside.</summary>
    public static RectangleF TrunkBox(in MapProp prop, IVectorArtLibrary? art)
    {
        if (art is null || !art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt))
        {
            return default;
        }

        uint h = Seed(in prop);
        CompiledVectorShape[] shapes = propArt.GroundVariants[propArt.SelectVariantIndex(h, out _)];
        float scale = StageScale(in prop) * (prop.Radius > 0.1f ? prop.Radius : propArt.DesignRadius) / propArt.DesignRadius;
        bool mirror = propArt.AllowMirror && ((h >> 5) & 1u) != 0;
        return BoxOf(shapes, IsContactShadow(shapes) ? 1 : 0, prop.WorldPosition, mirror ? -scale : scale, scale);
    }

    private static RectangleF BoxOf(CompiledVectorShape[] shapes, int first, Vector2 origin, float sx, float sy)
    {
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        for (int i = first; i < shapes.Length; i++)
        {
            ref readonly CompiledVectorShape shape = ref shapes[i];
            if (shape.PolygonPoints is { } points)
            {
                foreach (Vector2 point in points)
                {
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
            }
            else if (shape.Kind is VectorShapeKind.Ellipse)
            {
                min = Vector2.Min(min, shape.P0 - shape.P1);
                max = Vector2.Max(max, shape.P0 + shape.P1);
            }
            else
            {
                Vector2 end = shape.Kind is VectorShapeKind.Rect ? shape.P0 + shape.P1 : shape.P1;
                Vector2 half = new(shape.Thickness * 0.5f);
                min = Vector2.Min(min, Vector2.Min(shape.P0, end) - half);
                max = Vector2.Max(max, Vector2.Max(shape.P0, end) + half);
            }
        }

        if (min.X > max.X)
        {
            return default;
        }

        Vector2 a = origin + new Vector2(min.X * sx, min.Y * sy);
        Vector2 b = origin + new Vector2(max.X * sx, max.Y * sy);
        return new RectangleF(MathF.Min(a.X, b.X), a.Y, MathF.Abs(b.X - a.X), b.Y - a.Y);
    }

    /// <summary>
    /// Gets how large this tree's crown is drawn (0.86, 1 or 1.14), by where it stands. Only the drawn crown changes: the
    /// trunk, the collision and the radius that hides what is under it stay.
    /// </summary>
    public static float CanopyScale(in MapProp prop)
    {
        uint size = (Seed(in prop) >> 17) % 3u;
        return size == 0u ? 0.86f : size == 1u ? 1f : 1.14f;
    }

    /// <summary>Gets the brightness of this tree's crown, 0.90 to 1.08, by where it stands.</summary>
    public static float CanopyTint(in MapProp prop) => 0.90f + (0.18f * VectorArtHash.Hash01(Seed(in prop), 403));

    // Prop art starts with its contact shadow: a faint ellipse.
    private static bool IsContactShadow(CompiledVectorShape[] shapes) =>
        shapes.Length > 0 && shapes[0].Kind == VectorShapeKind.Ellipse && shapes[0].Color.A < 64;

    /// <summary>Snaps a world position to the art pixel grid; a zero pixel (no grid) leaves it.</summary>
    private static Vector2 SnapToArtPixel(Vector2 position, float pixel) =>
        pixel > 0f ? new Vector2(MathF.Round(position.X / pixel) * pixel, MathF.Round(position.Y / pixel) * pixel) : position;

    private static CompiledVectorShape Tinted(in CompiledVectorShape s, float tint) =>
        new(
            s.Kind,
            s.Bone,
            s.Facing,
            s.P0,
            s.P1,
            s.RotRad,
            s.Thickness,
            Scale(s.Color, tint),
            s.HasOutline,
            Scale(s.OutlineColor, tint),
            s.OutlineThickness,
            s.PolygonPoints,
            s.Role,
            s.Shade);

    private static ColorRgba Scale(ColorRgba c, float k) =>
        new(
            (byte)Math.Clamp(c.R * k, 0f, 255f),
            (byte)Math.Clamp(c.G * k, 0f, 255f),
            (byte)Math.Clamp(c.B * k, 0f, 255f),
            c.A);

    public static void DrawDestroyedRemnant(
        GeometryBatch batch,
        in MapProp prop,
        IVectorArtLibrary? art)
    {
        // A tree cleared at a growing stage (a dug-up stump, a cut sapling or young tree; ADR-040) leaves a clear tile.
        if (prop.GrowthStage != TreeGrowthStage.Mature || art is null || !art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt))
        {
            return;
        }

        DrawShapes(batch, in prop, propArt, propArt.RemnantVariants, RemnantScale(in prop, propArt), Vector2.Zero, 0f);
    }

    /// <summary>Gets the drawn scale of the prop's growth stage: smaller for a young tree.</summary>
    private static float StageScale(in MapProp prop) => prop.GrowthStage == TreeGrowthStage.Young ? YoungTreeScale : 1f;

    private static float RemnantScale(in MapProp prop, CompiledPropArt propArt) =>
        Math.Clamp((prop.Radius > 0.1f ? prop.Radius : propArt.DesignRadius) / propArt.DesignRadius, 0.75f, 1.35f);

    private static void DrawShapes(
        GeometryBatch batch,
        in MapProp prop,
        CompiledPropArt propArt,
        CompiledVectorShape[][] variants,
        float scale,
        Vector2 shakeOffset,
        float hitFlash)
    {
        uint h = Seed(in prop);
        int variantIdx = Math.Min(propArt.SelectVariantIndex(h, out _), variants.Length - 1);
        if (variantIdx < 0)
        {
            return;
        }

        CompiledVectorShape[] shapes = variants[variantIdx];
        bool mirror = propArt.AllowMirror && ((h >> 5) & 1u) != 0;
        float sx = mirror ? -scale : scale;
        BonePose pose = BonePose.Identity;
        Vector2 origin = prop.WorldPosition + shakeOffset;
        for (int i = 0; i < shapes.Length; i++)
        {
            RigShapePainter.DrawShapeAt(batch, in shapes[i], in pose, origin, sx, scale, hitFlash);
        }
    }

    public static bool TryGetLight(
        in MapProp prop,
        IVectorArtLibrary? art,
        out Vector2 position,
        out float radius,
        out ColorRgba color,
        out float intensity)
    {
        if (art is not null &&
            art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt) &&
            propArt.Light is { } lightCfg)
        {
            if (lightCfg.RareOnly)
            {
                uint h = Seed(in prop);
                _ = propArt.SelectVariantIndex(h, out bool isRare);
                if (!isRare)
                {
                    position = default;
                    radius = 0f;
                    color = default;
                    intensity = 0f;
                    return false;
                }
            }

            float scale = (prop.Radius > 0.1f ? prop.Radius : propArt.DesignRadius) / propArt.DesignRadius;
            position = prop.WorldPosition + (lightCfg.Offset * scale);
            radius = lightCfg.Radius * Math.Clamp(scale, 0.8f, 1.3f);
            color = lightCfg.Color;
            intensity = lightCfg.Intensity;
            return true;
        }

        position = default;
        radius = 0f;
        color = default;
        intensity = 0f;
        return false;
    }

    private static uint Seed(in MapProp prop)
    {
        uint x = BitConverter.SingleToUInt32Bits(prop.WorldPositionX);
        uint y = BitConverter.SingleToUInt32Bits(prop.WorldPositionY);
        uint h = (x * 0x9E3779B1u) ^ (y * 0x85EBCA77u) ^ ((uint)prop.Type * 0xC2B2AE3Du);
        h ^= h >> 15;
        h *= 0x2C1B3C6Du;
        h ^= h >> 12;
        return h;
    }

    // How far below the prop's middle its art meets the ground, in design units; the shadow under it does not count.
    private static float BaseOf(CompiledVectorShape[] shapes)
    {
        float lowest = 0f;
        for (int i = IsContactShadow(shapes) ? 1 : 0; i < shapes.Length; i++)
        {
            ref readonly CompiledVectorShape shape = ref shapes[i];
            if (shape.PolygonPoints is { } points)
            {
                foreach (Vector2 point in points)
                {
                    lowest = MathF.Max(lowest, point.Y);
                }
            }
            else
            {
                lowest = MathF.Max(lowest, shape.Kind == VectorShapeKind.Capsule ? MathF.Max(shape.P0.Y, shape.P1.Y) : shape.P0.Y + (shape.Kind == VectorShapeKind.Ellipse ? shape.P1.Y : shape.P1.Y * 0.5f));
            }
        }

        return lowest;
    }

    // Where a point of a standing prop is once the whole of it is pressed and turned about where it meets the ground.
    private static Vector2 AboutFoot(Vector2 foot, Vector2 point, float radians, float scaleY) =>
        foot + RigTilt.Rotate((point - foot) * new Vector2(1f, scaleY), radians);

    // Where the crown's art hangs from the foot: its own small lean, and its anchor when it is scaled unlike the trunk.
    private static Vector2 CrownOffset(in MapProp prop, CompiledPropArt propArt, float trunkScale, float scale, bool mirror)
    {
        Vector2 anchor = new(mirror ? -propArt.CrownAnchor.X : propArt.CrownAnchor.X, propArt.CrownAnchor.Y);
        return new Vector2((VectorArtHash.Hash01(Seed(in prop), 1) - 0.5f) * 6f * scale, 0f) + (anchor * (trunkScale - scale));
    }

    private static float HealthOf(in MapProp prop) =>
        prop.Destructibility.IsDestructible ? Math.Clamp(prop.Destructibility.HealthPercentage, 0f, 1f) : 1f;

    // A cell of the damage drawn on a prop: whole art pixels, larger on a larger prop.
    private static float SnappedCell(float pixel, float scale)
    {
        float grid = pixel > 0f ? pixel : CellUnits;
        return MathF.Max(1f, MathF.Round(CellUnits * MathF.Max(1f, scale) / grid)) * grid;
    }

    // A square of the grid at an offset from the prop's origin; the offset turns with a prop that is going over.
    private static void DrawCell(GeometryBatch batch, in DamageMarks marks, Vector2 offset, ColorRgba color)
    {
        Vector2 at = marks.Origin + RigTilt.Rotate(offset, marks.Turn);
        float cell = marks.Cell;
        batch.FillRectangle(
            new RectangleF(MathF.Round(at.X / cell) * cell, MathF.Round(at.Y / cell) * cell, cell, cell),
            color.WithAlpha((byte)(color.A * marks.Alpha / 255)));
    }

    private static void DrawAxeNotch(GeometryBatch batch, in DamageMarks marks, float trunkWidth, float leanOffset, int stage, uint h)
    {
        float side = (h & 1u) == 0 ? 1f : -1f;
        float cell = marks.Cell;
        Vector2 mouth = new((leanOffset * 0.4f) + (side * trunkWidth * 0.48f) - (side > 0f ? cell : 0f), 4f);
        ColorRgba heartwood = new(226, 188, 138, 255);
        ColorRgba crease = new(78, 44, 22, 255);
        (int In, int Down)[] cells = s_notches[stage - 1];
        foreach ((int inward, int down) in cells)
        {
            // The deepest cell of each row is in shadow.
            bool deepest = Array.IndexOf(cells, (inward + 1, down)) < 0;
            DrawCell(batch, in marks, mouth + (new Vector2(-side * inward, down) * cell), deepest ? crease : heartwood);
        }

        for (int i = 0; i <= stage; i++)
        {
            float dx = side * (4f + (VectorArtHash.Hash01(h, 210 + i) * 10f));
            float dy = 13f + (VectorArtHash.Hash01(h, 220 + i) * 5f);
            DrawCell(batch, in marks, new Vector2(dx, dy), heartwood);
        }
    }

    private static void DrawRockCracks(GeometryBatch batch, in DamageMarks marks, int stage, uint h, bool icy)
    {
        float side = (h & 1u) == 0 ? 1f : -1f;
        ColorRgba crack = icy ? new ColorRgba(240, 249, 255, 235) : new ColorRgba(20, 24, 36, 235);
        ColorRgba bevel = icy ? new ColorRgba(56, 189, 248, 175) : new ColorRgba(203, 213, 225, 130);
        for (int i = 0; i < s_crackCells[stage - 1]; i++)
        {
            (int x, int y) = s_cracks[i];
            DrawCell(batch, in marks, new Vector2((side * x) + 1f, y) * marks.Cell, bevel);
            DrawCell(batch, in marks, new Vector2(side * x, y) * marks.Cell, crack);
        }
    }

    private static void DrawShine(GeometryBatch batch, in DamageMarks marks, float strength)
    {
        ColorRgba glint = new(255, 248, 220, (byte)(255f * Math.Clamp(strength, 0f, 1f)));
        foreach ((int x, int y) in s_shine)
        {
            DrawCell(batch, in marks, new Vector2(x, y) * marks.Cell, glint);
        }
    }

    // Where the marks of damage are painted: the prop's origin, how far it has turned, the cell of the grid and its alpha.
    private readonly record struct DamageMarks(Vector2 Origin, float Turn, float Cell, byte Alpha = 255);
}
