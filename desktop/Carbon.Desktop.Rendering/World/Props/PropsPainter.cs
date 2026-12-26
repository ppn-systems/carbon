// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Passes;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.World.Props;

/// <summary>Draws the standing and falling props that were collected, each when its depth comes.</summary>
internal sealed class PropsPainter(LoadedArt art, PropsInView props, GrassBend grass, HeroSight sight, WeatherMarks marks)
{
    private static readonly ColorRgba s_spentShrineShade = new(12, 16, 28, 140);

    /// <summary>Starts the smoothing of the grass for a frame.</summary>
    public void BeginFrame(float time) => grass.BeginFrame(time);

    public void DrawStanding(in WorldFrame frame, GeometryBatch batch, int index)
    {
        ref readonly PropPayload standing = ref props.Standing[index];
        // Trampled low vegetation bends only on Medium and up; the wind lean still applies everywhere.
        float sway = grass.Sway(in standing.Prop, frame.Time, frame.Wind, frame.TileSize, trampled: !frame.Plain);
        VectorPropRenderer.DrawGround(
            batch, in standing.Prop, art.Library, standing.ShakeOffset, standing.HitFlash, sway,
            standing.ScaleY, standing.Shine, this.TrunkAlpha(in standing.Prop));
        marks.Caps.OnBody(batch, frame.Chunks, in standing.Prop, art.Library, standing.ShakeOffset);
        DimSpentShrine(in frame, batch, in standing.Prop);
    }

    public void DrawFalling(in WorldFrame frame, GeometryBatch batch, int index)
    {
        FallingProp fallen = props.Falls[index];
        PropFallPose pose = PropFallPose.Sample(fallen.Kind, fallen.Age, frame.Feel.ReduceMotion);
        if (pose.Opacity <= 0f)
        {
            return;
        }

        float radians = VectorPropRenderer.DamageLean(fallen.Prop) + (fallen.Side * pose.Radians);
        float flash = props.TryGetHit(fallen.TileX, fallen.TileY, out Feedback.PropHitState hit) ? StruckPropLook.Flash(in hit, frame.Feel) : 0f;
        VectorPropRenderer.DrawFalling(batch, fallen.Prop, art.Library, radians, pose.ScaleY, (byte)(255f * pose.Opacity), flash);
    }

    // ADR-126: a shrine the player prayed at today lies in shade until the next UTC day.
    private static void DimSpentShrine(in WorldFrame frame, GeometryBatch batch, in MapProp prop)
    {
        if (prop.Type == MapPropKind.AncientShrine &&
            frame.World.Travel.Shrines.IsSpent(
                (int)MathF.Floor(prop.WorldPositionX / frame.TileSize),
                (int)MathF.Floor(prop.WorldPositionY / frame.TileSize)))
        {
            batch.FillCircle(prop.WorldPosition + new Vector2(0f, -8f), 18f * prop.Scale, s_spentShrineShade, segments: 16);
        }
    }

    // A trunk that stands before the hero lets them show through.
    private byte TrunkAlpha(in MapProp prop) => prop.HasCanopy
        ? sight.Trunk(SightKeys.Of(in prop, trunk: true), VectorPropRenderer.TrunkBox(in prop, art.Library), prop.GroundFootprintY)
        : byte.MaxValue;
}
