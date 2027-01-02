// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.Rendering.World.Props;
using Carbon.App.Rendering.World.Weathering;
using Carbon.App.VectorArt.Rendering;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Data;

namespace Carbon.App.Rendering.Composition.Passes;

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
            if (remnants[i].Type == MapPropKind.GreatRock)
            {
                GreatRockPainter.DrawRemnant(batch, in remnants[i], art.Library, GreatRockPainter.MineOf(frame.Chunks, in remnants[i]));
            }
            else if (remnants[i].Type == MapPropKind.CrackedWall)
            {
                CrackedWallPainter.DrawRemnant(batch, in remnants[i], art.Library, GreatRockPainter.MineOf(frame.Chunks, in remnants[i]));
            }
            else
            {
                VectorPropRenderer.DrawDestroyedRemnant(batch, in remnants[i], art.Library);
            }

            marks.Caps.OnRemnant(batch, frame.Chunks, in remnants[i], art.Library);
        }
    }
}
