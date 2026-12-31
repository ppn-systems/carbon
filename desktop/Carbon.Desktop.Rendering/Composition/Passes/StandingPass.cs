// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Rendering.World.Structures.Lighting;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>Draws everything that stands, north to south.</summary>
internal sealed class StandingPass(
    PropsPainter props, FiguresPainter figures, HousesPass houses, LighthouseRenderer lighthouses, HeroSight sight,
    GrassBend grass)
{
    public void Draw(
        in WorldFrame frame,
        GeometryBatch batch,
        List<PointLight> lights,
        DepthOrder order,
        RectangleF hero,
        in FigureViews views,
        in HeroViews own,
        ITravelSession travel)
    {
        sight.BeginFrame(frame.Dt, hero);
        grass.BeginFrame(frame.Time);
        ReadOnlySpan<DepthKey> keys = order.Sorted();
        for (int i = 0; i < keys.Length; i++)
        {
            ref readonly DepthKey key = ref keys[i];
            switch (key.Kind)
            {
                case DepthKind.Prop:
                    props.DrawStanding(in frame, batch, key.Index);
                    break;
                case DepthKind.FallingProp:
                    props.DrawFalling(in frame, batch, key.Index);
                    break;
                case DepthKind.LocalEntity:
                    figures.DrawOwn(in frame, batch, key.Index, in views, in own, travel);
                    break;
                case DepthKind.RemoteEntity:
                    figures.DrawOther(in frame, batch, lights, key.Index, in views, own.Combat);
                    break;
                case DepthKind.DyingMonster:
                    figures.DrawDying(in frame, batch, key.Index, views.Terrain);
                    break;
                case DepthKind.HouseLayer:
                    houses.DrawLayer(in frame, batch, key.Index);
                    break;
                case DepthKind.Lighthouse:
                    lighthouses.DrawTower(in frame, batch, key.Index);
                    break;
                default:
                    break;
            }
        }
    }
}
