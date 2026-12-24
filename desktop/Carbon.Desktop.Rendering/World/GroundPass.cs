// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.World;

/// <summary>Draws what lies on the ground under everything that stands (SRP).</summary>
internal static class GroundPass
{
    /// <summary>The sun shadow of a tree, from the trunk's foot, as long as its crown is high.</summary>
    public static void DrawTreeShadow(GeometryBatch batch, in SunShadow.State sun, in MapProp tree) =>
        SunShadow.Draw(batch, in sun, new Vector2(tree.WorldPositionX, tree.WorldPositionY + (10f * tree.Scale)), tree.CanopyRadius * 0.75f, -2f * tree.CanopyOffsetY, 62f);
}
