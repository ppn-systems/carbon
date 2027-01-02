// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.Mines;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.Rendering.World.Underground.Motherlode;
using Carbon.App.Rendering.World.Weathering;
using Carbon.App.VectorArt.Rendering;
using Carbon.App.VectorArt.Rendering.Props;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;

namespace Carbon.App.Rendering.World.Props;

/// <summary>Draws the standing and falling props that were collected, each when its depth comes.</summary>
internal sealed class PropsPainter(
    IArtInUse art, PropsInView props, PropImpactPresenter impacts, GrassBend grass, HeroSight sight, WeatherMarks marks)
{
    private readonly PropRimShapes _edges = new();

    public void DrawStanding(in WorldFrame frame, GeometryBatch batch, int index)
    {
        ref readonly PropPayload standing = ref props.Standing[index];
        if (standing.Prop.Type == MapPropKind.Motherlode)
        {
            MotherlodePainter.Draw(
                batch, in standing.Prop, standing.Prop.WorldPosition + standing.ShakeOffset, standing.HitFlash, frame.Time, frame.Feel.ReduceMotion);
            return;
        }

        if (standing.Prop.Type == MapPropKind.GreatRock)
        {
            GreatRockPainter.Draw(
                batch, in standing.Prop, art.Library, GreatRockPainter.MineOf(frame.Chunks, in standing.Prop),
                standing.ShakeOffset, standing.HitFlash, standing.ScaleY);
            marks.Caps.OnBody(batch, frame.Chunks, in standing.Prop, art.Library, standing.ShakeOffset);
            return;
        }

        if (standing.Prop.Type == MapPropKind.CrackedWall)
        {
            CrackedWallPainter.Draw(
                batch, in standing.Prop, art.Library, GreatRockPainter.MineOf(frame.Chunks, in standing.Prop), frame.Time,
                frame.Feel.ReduceMotion, standing.ShakeOffset, standing.HitFlash);
            return;
        }

        // Trampled low vegetation bends only on Medium and up; the wind lean still applies everywhere.
        float sway = grass.Sway(in standing.Prop, frame.Wind, frame.TileSize, trampled: !frame.Plain);
        if (standing.Prop.HasCollision && frame.Chunks.Generator is UnderworldWorldGenerator deep)
        {
            Vector2 foot = standing.Prop.WorldPosition / frame.TileSize;
            VectorPropRenderer.DrawRim(
                batch, in standing.Prop, art.Library, _edges, new PropMotion(standing.ShakeOffset, sway, standing.ScaleY),
                DeepLooks.Of(deep.RegionAt((int)MathF.Floor(foot.X), (int)MathF.Floor(foot.Y))).Rim);
        }

        VectorPropRenderer.DrawGround(
            batch, in standing.Prop, art.Library, standing.ShakeOffset, standing.HitFlash, sway,
            standing.ScaleY, standing.Shine, this.TrunkAlpha(in standing.Prop), standing.Asleep ? SpentShrines.Brightness : 0f);
        marks.Caps.OnBody(batch, frame.Chunks, in standing.Prop, art.Library, standing.ShakeOffset);
        this.BurnBrazier(in frame, batch, in standing.Prop);
    }

    public void DrawFalling(in WorldFrame frame, GeometryBatch batch, int index)
    {
        FallingProp fallen = impacts.Falls[index];
        PropFallPose pose = PropFallPose.Sample(fallen.Kind, fallen.Age, frame.Feel.ReduceMotion);
        if (pose.Opacity <= 0f)
        {
            return;
        }

        if (fallen.Kind == PropFallKind.Shatter)
        {
            GreatRockShatter.Draw(
                batch, fallen.Prop, art.Library, GreatRockPainter.MineOf(frame.Chunks, fallen.Prop), fallen.Age);
            return;
        }

        // Under Reduce Motion a great rock leaves as any rock does.
        if (fallen.Prop.Type == MapPropKind.GreatRock)
        {
            GreatRockPainter.Draw(
                batch, fallen.Prop, art.Library, GreatRockPainter.MineOf(frame.Chunks, fallen.Prop),
                scaleY: pose.ScaleY, alpha: (byte)(255f * pose.Opacity));
            return;
        }

        float radians = PropStance.LeanOf(fallen.Prop) + (fallen.Side * pose.Radians);
        float flash = impacts.TryGetHit(fallen.TileX, fallen.TileY, out PropHitState hit) ? StruckPropLook.Flash(in hit, frame.Feel) : 0f;
        VectorPropRenderer.DrawFalling(batch, fallen.Prop, art.Library, radians, pose.ScaleY, (byte)(255f * pose.Opacity), flash);
    }

    // A soul brazier burns in the colour of its own light.
    private void BurnBrazier(in WorldFrame frame, GeometryBatch batch, in MapProp prop)
    {
        if (prop.Type != MapPropKind.SoulBrazier ||
            !PropLights.TryGet(in prop, art.Library, out _, out _, out ColorRgba colour, out _))
        {
            return;
        }

        float cell = WildPixels.Length(1.5f, WildPixels.Of(batch));
        float seed = AmbientAnimator.Hash01(911u, (int)prop.WorldPosition.X ^ (int)prop.WorldPosition.Y);
        Vector2 foot = WildPixels.Snap(prop.WorldPosition + new Vector2(0f, -8f), cell);
        SoulFlame.Draw(batch, foot, cell, frame.Time, seed, frame.Feel.ReduceMotion, colour);
    }

    // A trunk that stands before the hero lets them show through.
    private byte TrunkAlpha(in MapProp prop) => prop.HasCanopy
        ? sight.Trunk(SightKeys.Of(in prop, trunk: true), PropStance.TrunkBox(in prop, art.Library), prop.GroundFootprintY)
        : byte.MaxValue;
}
