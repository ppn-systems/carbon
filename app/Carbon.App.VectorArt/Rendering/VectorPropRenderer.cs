// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Painting;
using Carbon.App.VectorArt.Rendering.Props;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Data;

namespace Carbon.App.VectorArt.Rendering;

/// <summary>
/// Draws a prop of the natural world from its art: trunk and crown with wind and hit flash, the stump, the sapling and the
/// falling tree. Allocates nothing.
/// </summary>
internal static class VectorPropRenderer
{
    // How far the edge of DrawRim stands out, in world units: one art pixel.
    private const float RimWidth = 1.5f;

    // A shape narrower than this both ways is a detail inside the body.
    private const float FineBelow = 7f;

    public static void DrawGround(
        GeometryBatch batch,
        in MapProp prop,
        IVectorArtLibrary? art,
        Vector2 shakeOffset = default,
        float hitFlash = 0f,
        float swayX = 0f,
        float scaleY = 1f,
        float shine = 0f,
        byte alpha = 255,
        float brightness = 0f)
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
                DrawUpright(batch, in prop, saplingArt, saplingArt.GroundBodies[0], shakeOffset, hitFlash);
            }

            return;
        }

        if (!art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt))
        {
            return;
        }

        if (prop.GrowthStage == TreeGrowthStage.Stump)
        {
            DrawRemnant(batch, in prop, art, shakeOffset, hitFlash);
            return;
        }

        PropStance stance = PropStance.Of(in prop, propArt);
        float leanRad = (VectorArtHash.Hash01(stance.Seed, 1) - 0.5f) * 0.08f;

        // Trampled low vegetation (FoliageTrample) leans about its base: the top moves by swayX, the roots stay put.
        // Trees, rocks and structures ignore swayX (caller passes 0); with swayX == 0 the lean is bit-identical to the untrampled draw.
        if (swayX != 0f)
        {
            leanRad += swayX / MathF.Max(prop.Radius * 2f, 4f);
        }

        BonePose pose = BonePose.Identity;
        pose.RotRad = leanRad;

        // Tilt turns after mirroring, so trunk and crown go to the same side whichever way the art faces.
        pose.TiltRadians = stance.Lean;

        // Damaged, it leans about its foot, as its crown does; struck, a bush is pressed down to it.
        Vector2 origin = stance.AboutFoot(prop.WorldPosition, stance.Lean, scaleY) + shakeOffset;

        // A tree standing on its canopy shade needs no oval of its own under the trunk.
        int first = prop.HasCanopy ? stance.Body.FirstSolid : 0;
        ShapePlacement at = new(Vector2.Zero, in pose, origin, stance.ScaleX, stance.Scale * scaleY);
        ShapeColouring colouring = new(hitFlash, alpha) { Brightness = brightness };
        ShapeListPainter.Draw(batch, stance.Body.Shapes.AsSpan(first), in at, in colouring);

        PropDamage.Marks marks = PropDamage.MarksAt(batch, in stance, origin, 0f, alpha);
        PropDamage.Draw(batch, in prop, in stance, propArt, in marks, (leanRad + stance.Lean) * 26f);
        if (shine > 0f && prop.Category == PropCategory.Mineral)
        {
            PropDamage.DrawShine(batch, in marks, shine);
        }
    }

    /// <summary>
    /// Draws the body of a standing prop in one colour, a little up and to each side, to be laid under the prop itself: a
    /// thin edge round its head by which it is seen where no light reaches.
    /// </summary>
    public static void DrawRim(GeometryBatch batch, in MapProp prop, IVectorArtLibrary? art, Vector2 shakeOffset, ColorRgba colour)
    {
        if (art is null || !prop.IsFullStage || !art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt))
        {
            return;
        }

        PropStance stance = PropStance.Of(in prop, propArt);
        BonePose pose = BonePose.Identity;
        pose.RotRad = (VectorArtHash.Hash01(stance.Seed, 1) - 0.5f) * 0.08f;
        pose.TiltRadians = stance.Lean;
        Vector2 origin = stance.AboutFoot(prop.WorldPosition, stance.Lean, 1f) + shakeOffset;
        // The shadow under it gets no edge.
        int first = stance.Body.FirstSolid;
        ShapeColouring colouring = new(0f, byte.MaxValue) { Flat = colour };
        CompiledVectorShape[] shapes = stance.Body.Shapes;
        for (int side = -1; side <= 1; side += 2)
        {
            ShapePlacement at = new(Vector2.Zero, in pose, origin + new Vector2(side * RimWidth, -RimWidth), stance.ScaleX, stance.Scale);
            for (int i = first; i < shapes.Length; i++)
            {
                // Glows and fine details add nothing to the edge of a body.
                if (MakesEdge(in shapes[i]))
                {
                    ShapeListPainter.Draw(batch, shapes.AsSpan(i, 1), in at, in colouring);
                }
            }
        }
    }

    private static bool MakesEdge(in CompiledVectorShape shape)
    {
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        shape.Grow(ref min, ref max);
        return shape.Color.A >= ShapeColouring.SolidFrom && MathF.Max(max.X - min.X, max.Y - min.Y) >= FineBelow;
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

        PropStance stance = PropStance.Of(in prop, propArt);
        BonePose pose = BonePose.Identity;
        pose.TiltRadians = radians;
        CompiledVectorShape[] ground = stance.Body.Shapes;

        // The shadow under it does not turn with it.
        int first = stance.Body.FirstSolid;
        ShapeListPainter.Draw(batch, ground.AsSpan(0, first), prop.WorldPosition, stance.ScaleX, stance.Scale, alpha: alpha);

        Vector2 body = stance.AboutFoot(prop.WorldPosition, radians, scaleY);
        ShapePlacement at = new(Vector2.Zero, in pose, body, stance.ScaleX, stance.Scale * scaleY);
        ShapeColouring colouring = new(hitFlash, alpha);
        ShapeListPainter.Draw(batch, ground.AsSpan(first), in at, in colouring);

        PropDamage.Marks marks = PropDamage.MarksAt(batch, in stance, body, radians, alpha);
        PropDamage.Draw(batch, in prop, in stance, propArt, in marks, 0f);

        if (!propArt.HasCanopy || !prop.IsFullStage)
        {
            return;
        }

        Vector2 origin = stance.AboutFoot(stance.CrownHang(), radians, scaleY);
        ShapePlacement crownAt = new(Vector2.Zero, in pose, origin, stance.CrownScaleX, stance.CrownScale * scaleY);
        ShapeColouring leaves = new(0f, alpha) { Brightness = PropStance.CanopyTintOf(in prop) };
        ShapeListPainter.Draw(batch, stance.Crown, in crownAt, in leaves);
    }

    public static void DrawCanopy(
        GeometryBatch batch,
        in MapProp prop,
        IVectorArtLibrary? art,
        byte alpha,
        float swayX = 0f)
    {
        if (!PropStance.TryGetCrownDrawing(in prop, art, out CompiledVectorShape[] shapes, out Vector2 hung, out Vector2 size))
        {
            return;
        }

        BonePose pose = BonePose.Identity;
        pose.TiltRadians = PropStance.LeanOf(in prop);
        Vector2 origin = SnapToArtPixel(hung + new Vector2(swayX, 0f), batch.MinLineThickness);
        ShapePlacement at = new(Vector2.Zero, in pose, origin, size.X, size.Y);
        ShapeColouring leaves = new(0f, alpha) { Brightness = PropStance.CanopyTintOf(in prop) };
        ShapeListPainter.Draw(batch, shapes, in at, in leaves);
    }

    public static void DrawDestroyedRemnant(
        GeometryBatch batch,
        in MapProp prop,
        IVectorArtLibrary? art)
    {
        // A tree cleared at a growing stage (a dug-up stump, a cut sapling or young tree; ADR-040) leaves a clear tile.
        if (prop.GrowthStage != TreeGrowthStage.Mature)
        {
            return;
        }

        DrawRemnant(batch, in prop, art, Vector2.Zero, 0f);
    }

    /// <summary>Snaps a world position to the art pixel grid; a zero pixel (no grid) leaves it.</summary>
    private static Vector2 SnapToArtPixel(Vector2 position, float pixel) =>
        pixel > 0f ? new Vector2(MathF.Round(position.X / pixel) * pixel, MathF.Round(position.Y / pixel) * pixel) : position;

    // What is left of a prop, hung where the stance says, which is where its cap of snow is laid.
    private static void DrawRemnant(GeometryBatch batch, in MapProp prop, IVectorArtLibrary? art, Vector2 shakeOffset, float hitFlash)
    {
        if (PropStance.TryGetRemnantDrawing(in prop, art, out CompiledVectorShape[] shapes, out Vector2 origin, out Vector2 scale))
        {
            ShapeListPainter.Draw(batch, shapes, origin + shakeOffset, scale.X, scale.Y, hitFlash);
        }
    }

    // Art drawn at its own size, mirrored or not.
    private static void DrawUpright(
        GeometryBatch batch, in MapProp prop, CompiledPropArt propArt, CompiledVectorShape[][] variants, Vector2 shakeOffset,
        float hitFlash)
    {
        uint h = PropStance.SeedOf(in prop);
        int variantIdx = Math.Min(propArt.SelectVariantIndex(h, out _), variants.Length - 1);
        if (variantIdx < 0)
        {
            return;
        }

        float sx = propArt.AllowMirror && ((h >> 5) & 1u) != 0 ? -1f : 1f;
        ShapeListPainter.Draw(batch, variants[variantIdx], prop.WorldPosition + shakeOffset, sx, 1f, hitFlash);
    }
}
