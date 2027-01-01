// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.World.Arenas;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.Rendering.World.Underground.Motherlode;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.Composition.Passes;

/// <summary>What lies on the ground under everything that stands: arenas, the marks of moments and rift pools.</summary>
internal sealed class GroundEffectsPass(DuelRingPresenter duelRing, WarFlagPresenter warFlags, WorldEffectsPass moments)
{
    public void Draw(in WorldFrame frame, GeometryBatch batch, List<PointLight> lights, in FigureViews views, in HeroViews own)
    {
        duelRing.Draw(batch, frame.Time, frame.Dt, frame.Feel, frame.Plain);
        if (!frame.Plain)
        {
            duelRing.AppendLights(lights, frame.Light.Night);
        }

        warFlags.Draw(batch, frame.TileSize, frame.Time, frame.Dt, frame.Wind, frame.Feel, frame.Plain);
        moments.DrawGround(in frame, batch, lights, in views, in own);
        RiftView rift = own.Rift.View;
        RiftPools.Draw(batch, in rift, frame.Hero, frame.TileSize, frame.Time, frame.Feel.ReduceMotion);
    }
}
