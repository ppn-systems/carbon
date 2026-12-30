// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Arenas;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.Underground.Motherlode;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>What lies on the ground under everything that stands: arenas, the marks of moments and rift pools.</summary>
internal sealed class GroundEffectsPass(DuelRingPresenter duelRing, WarFlagPresenter warFlags, WorldEffectsPass moments)
{
    public void Draw(in WorldFrame frame, GeometryBatch batch, List<PointLight> lights)
    {
        duelRing.Draw(batch, frame.Time, frame.Dt, frame.Feel, frame.Plain);
        if (!frame.Plain)
        {
            duelRing.AppendLights(lights, frame.Light.Night);
        }

        warFlags.Draw(batch, frame.TileSize, frame.Time, frame.Dt, frame.Wind, frame.Feel, frame.Plain);
        moments.DrawGround(in frame, batch, lights);
        RiftView rift = frame.World.Rift.View;
        RiftPools.Draw(batch, in rift, frame.Hero, frame.TileSize, frame.Time, frame.Feel.ReduceMotion);
    }
}
