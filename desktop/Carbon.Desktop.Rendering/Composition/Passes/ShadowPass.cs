// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>Draws the sun shadows of trees and props and what is left of the broken ones.</summary>
internal sealed class ShadowPass(PropsInView props, LoadedArt art, WeatherMarks marks)
{
    public void Draw(in WorldFrame frame, GeometryBatch batch)
    {
        SunShadow.State sun = frame.Sun;
        ReadOnlySpan<CanopyPayload> trees = props.Canopies;
        for (int i = 0; i < trees.Length; i++)
        {
            GroundPass.DrawTreeShadow(batch, in sun, in trees[i].Prop);
        }

        ReadOnlySpan<PropPayload> standing = props.Standing;
        for (int i = 0; i < standing.Length; i++)
        {
            ref readonly MapProp prop = ref standing[i].Prop;
            if (!prop.HasCanopy && GroundPass.CastsShadow(prop.Type))
            {
                ContactShadow.DrawProp(batch, in sun, GroundPass.ShadowFoot(in prop), prop.Radius);
            }
        }

        ReadOnlySpan<MapProp> remnants = props.Remnants;
        for (int i = 0; i < remnants.Length; i++)
        {
            VectorPropRenderer.DrawDestroyedRemnant(batch, in remnants[i], art.Library);
            marks.Caps.OnRemnant(batch, frame.Chunks, in remnants[i], art.Library);
        }
    }
}
