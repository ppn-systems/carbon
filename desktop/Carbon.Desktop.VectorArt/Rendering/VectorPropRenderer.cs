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

    public static void DrawGround(
        GeometryBatch batch,
        in MapProp prop,
        IVectorArtLibrary? art,
        Vector2 shakeOffset = default,
        float hitFlash = 0f,
        float swayX = 0f,
        bool underCanopyShade = false)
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
        float sy = scale;

        float hpRatio = prop.Destructibility.IsDestructible
            ? Math.Clamp(prop.Destructibility.HealthPercentage, 0f, 1f)
            : 1f;
        float tiltPx = hpRatio < 0.99f ? (1f - hpRatio) * ((h & 1u) == 0 ? 0.10f : -0.10f) : 0f;
        float leanRad = ((VectorArtHash.Hash01(h, 1) - 0.5f) * 0.08f) + tiltPx;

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
            ScaleX = 1f,
            ScaleY = 1f,
        };

        Vector2 origin = prop.WorldPosition + shakeOffset;

        // A tree standing on its canopy shade needs no oval of its own under the trunk.
        int first = underCanopyShade && prop.HasCanopy && IsContactShadow(shapes) ? 1 : 0;
        for (int i = first; i < shapes.Length; i++)
        {
            RigShapePainter.DrawShapeAt(batch, in shapes[i], in pose, origin, sx, sy, hitFlash);
        }

        if (hpRatio < 0.99f)
        {
            if (propArt.IsWoody)
            {
                DrawAxeNotch(batch, origin, 10f * scale, leanRad * 26f, hpRatio, h);
            }
            else if (prop.Category == PropCategory.Mineral)
            {
                DrawRockCracks(batch, origin, prop.Radius, hpRatio, h, propArt.IsIcy);
            }
        }
    }

    public static void DrawCanopy(
        GeometryBatch batch,
        in MapProp prop,
        IVectorArtLibrary? art,
        byte alpha,
        float swayX = 0f,
        float damageTilt = 0f)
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
        float leanOffset = (VectorArtHash.Hash01(h, 1) - 0.5f) * 6f * scale;

        BonePose pose = BonePose.Identity;
        Vector2 origin = prop.WorldPosition + new Vector2(swayX + damageTilt + leanOffset, 0f);
        origin += new Vector2(mirror ? -propArt.CrownAnchor.X : propArt.CrownAnchor.X, propArt.CrownAnchor.Y) * (trunkScale - scale);
        origin = SnapToArtPixel(origin, batch.MinLineThickness);
        for (int i = 0; i < shapes.Length; i++)
        {
            CompiledVectorShape tinted = Tinted(in shapes[i], tint);
            RigShapePainter.DrawShapeAt(batch, in tinted, in pose, origin, sx, sy, hitFlash: 0f, alpha: alpha);
        }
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

    private static void DrawAxeNotch(GeometryBatch batch, Vector2 pos, float trunkWidth, float leanOffset, float hpRatio, uint h)
    {
        float severity = Math.Clamp(1f - hpRatio, 0.12f, 1f);
        float sideSign = (h & 1u) == 0 ? 1f : -1f;
        float yCenter = pos.Y + 5f;
        float outerX = pos.X + (leanOffset * 0.4f) + (sideSign * trunkWidth * 0.48f);
        float innerX = outerX - (sideSign * trunkWidth * (0.26f + (0.45f * severity)));
        float halfOpen = 2.4f + (severity * 3.8f);

        ColorRgba heartwood = new(226, 188, 138, 255);
        ColorRgba shadowCrease = new(78, 44, 22, 240);
        batch.FillTriangle(
            new Vector2(outerX, yCenter - halfOpen),
            new Vector2(outerX, yCenter + halfOpen),
            new Vector2(innerX, yCenter),
            heartwood);
        batch.DrawLine(new Vector2(outerX, yCenter), new Vector2(innerX, yCenter), shadowCrease, 1.6f);

        int chips = 2 + (int)(severity * 4f);
        for (int i = 0; i < chips; i++)
        {
            float dx = sideSign * (4f + (VectorArtHash.Hash01(h, 210 + i) * 10f));
            float dy = 13f + (VectorArtHash.Hash01(h, 220 + i) * 5f);
            batch.FillRectangle(new RectangleF(pos.X + dx, pos.Y + dy, 3f, 1.8f), heartwood);
        }
    }

    private static void DrawRockCracks(GeometryBatch batch, Vector2 pos, float r, float hpRatio, uint h, bool icy)
    {
        float damage = Math.Clamp(1f - hpRatio, 0.1f, 1f);
        int crackCount = hpRatio < 0.35f ? 5 : hpRatio < 0.70f ? 3 : 2;
        ColorRgba crackColor = icy ? new ColorRgba(240, 249, 255, 235) : new ColorRgba(16, 19, 26, 238);
        ColorRgba bevelColor = icy ? new ColorRgba(56, 189, 248, 175) : new ColorRgba(203, 213, 225, 110);
        float stroke = 1.4f + (damage * 1.4f);

        for (int i = 0; i < crackCount; i++)
        {
            float angle = (VectorArtHash.Hash01(h, 300 + i) * MathF.Tau) + (i * 1.1f);
            float reach = r * (0.38f + (0.46f * damage));
            Vector2 mid = pos + new Vector2(MathF.Cos(angle) * reach * 0.48f, MathF.Sin(angle) * reach * 0.36f);
            Vector2 tip = pos + new Vector2(MathF.Cos(angle + 0.32f) * reach, MathF.Sin(angle + 0.32f) * reach * 0.8f);
            batch.DrawLine(pos + new Vector2(0.8f, 0.8f), mid + new Vector2(0.8f, 0.8f), bevelColor, stroke);
            batch.DrawLine(pos, mid, crackColor, stroke);
            batch.DrawLine(mid, tip, crackColor, stroke * 0.8f);

            if (damage > 0.45f)
            {
                Vector2 fork = mid + new Vector2(MathF.Cos(angle - 0.55f) * reach * 0.45f, MathF.Sin(angle - 0.55f) * reach * 0.38f);
                batch.DrawLine(mid, fork, crackColor, stroke * 0.7f);
            }
        }

        int flecks = 2 + (int)(damage * 4f);
        for (int i = 0; i < flecks; i++)
        {
            float angle = VectorArtHash.Hash01(h, 340 + i) * MathF.Tau;
            float dist = r * (0.85f + (VectorArtHash.Hash01(h, 350 + i) * 0.35f));
            Vector2 shard = pos + new Vector2(MathF.Cos(angle) * dist, (MathF.Sin(angle) * dist * 0.65f) + 3f);
            batch.FillCircle(shard, 2.1f, new ColorRgba(100, 116, 139, 220), 5);
        }
    }
}
