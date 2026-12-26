// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.World.Passes;

/// <summary>Draws the crowns of the trees over the figures, and the leaves they let fall.</summary>
internal sealed class CanopyPass(PropsInView props, LoadedArt art, HeroSight sight, WeatherMarks marks)
{
    public void Draw(in WorldFrame frame, GeometryBatch batch)
    {
        ReadOnlySpan<CanopyKey> order = props.CrownOrder();
        ReadOnlySpan<CanopyPayload> crowns = props.Canopies;
        for (int i = 0; i < order.Length; i++)
        {
            ref readonly CanopyPayload crown = ref crowns[order[i].Index];
            MapProp tree = crown.Prop;
            float sway = WindField.SwayWithStrength(frame.Time, tree.WorldPosition, frame.Wind, tree.Scale);
            byte alpha = sight.Over(SightKeys.Of(in tree, trunk: false), VectorPropRenderer.CrownBox(in tree, art.Library), HeroSight.CrownFaded);
            VectorPropRenderer.DrawCanopy(batch, in tree, art.Library, alpha, sway + crown.ShakeX);
            marks.Caps.OnCrown(batch, frame.Chunks, in tree, art.Library, sway + crown.ShakeX, alpha);
            marks.Drips.AddCrown(frame.Chunks, in tree, VectorPropRenderer.CrownBox(in tree, art.Library));
            if (alpha == 255)
            {
                // Leaves leave the canopy centre and land on the ground about 12 units below the prop origin.
                Vector2 canopy = tree.WorldPosition + new Vector2(sway, tree.CanopyOffsetY);
                uint seed = ((uint)(int)tree.WorldPositionX * 73856093u) ^ ((uint)(int)tree.WorldPositionY * 19349663u);
                FallingLeaves.Draw(batch, in tree, seed, canopy, (12f * tree.Scale) - tree.CanopyOffsetY, frame.Time, frame.Light.Rain, frame.Wind);
            }
        }
    }
}
