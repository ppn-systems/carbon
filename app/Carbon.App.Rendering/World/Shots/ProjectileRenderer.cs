// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Effects.Skills;
using Carbon.App.Rendering.World.Shots.Shapes;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.World.Shots;

/// <summary>
/// Draws one replicated shot: the picture its row of the <see cref="ShotTable"/> names, and its light. Where it ends is
/// shown by the <see cref="ShotStage"/>.
/// </summary>
internal static class ProjectileRenderer
{
    public static void Draw(GeometryBatch batch, in RemoteEntityView shot, List<PointLight> lights, float time, in ShotSettings settings)
    {
        ShotKind kind = ShotTable.Of(shot.ArchetypeId);
        Vector2 at = shot.Position + ShotPainter.Height;
        PixelSurface surface = new(batch);
        ShotPainter.Paint(ref surface, at, shot.Velocity, kind, ShotPose.Second(kind, time, in settings), shot.IsHostile, in settings);
        if (ShotGlow.TryOf(kind, shot.IsHostile, at, in settings, out PointLight light))
        {
            lights.Add(light);
        }
    }
}
