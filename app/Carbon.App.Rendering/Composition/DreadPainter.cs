// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Rendering.Atmospherics.Dread;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.VectorArt;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;

namespace Carbon.App.Rendering.Composition;

/// <summary>
/// Hands each seen sign to its painter at its place in the frame (prompt 477). With motion reduced nothing passes or
/// stirs, with flashes reduced no light sinks or goes out: such a sign is then only heard. Allocation-free.
/// </summary>
internal static class DreadPainter
{
    /// <summary>What lies on the ground, under everything that stands.</summary>
    public static void DrawGround(in WorldFrame frame, GeometryBatch batch, in DreadView dread)
    {
        if (frame.Chunks.Generator is not UnderworldWorldGenerator)
        {
            return;
        }

        FloorRelics.Draw(batch, frame.Chunks, frame.View);
        Sign sign = dread.Sign;
        if (frame.Feel.ReduceMotion)
        {
            return;
        }

        if (sign.Kind == SignKind.Shape)
        {
            ShapeSign.Draw(batch, in sign, frame.TileSize, WildPixels.Of(batch));
        }
        else if (sign.Kind == SignKind.Ripple)
        {
            RippleSign.Draw(batch, in sign, frame.Chunks, WildPixels.Of(batch));
        }
    }

    /// <summary>What a sign takes from the lights of the world, before they are drawn.</summary>
    public static void DimLights(List<PointLight> lights, in DreadView dread, float tileSize, ImpactFeelOptions feel)
    {
        Sign sign = dread.Sign;
        if (sign.Kind == SignKind.GlowcapsDark && !feel.ReduceMotion && !feel.ReduceFlashes)
        {
            GlowcapsSign.Dim(lights, in sign, tileSize);
        }
    }

    /// <summary>Gets the carried light of the frame.</summary>
    public static PlayerLightProfile Carried(in PlayerLightProfile light, in DreadView dread, ImpactFeelOptions feel)
    {
        Sign sign = dread.Sign;
        return sign.Kind == SignKind.LanternSinks && !feel.ReduceFlashes ? LanternSign.Of(in light, in sign) : light;
    }

    /// <summary>Draws what shows in a crystal, over the crystal and before the light falls on both.</summary>
    public static void DrawInCrystals(
        in WorldFrame frame, GeometryBatch batch, in DreadView dread, HeroEcho echo, in FigureViews views, IVectorArtLibrary? art)
    {
        Sign sign = dread.Sign;
        if (sign.Kind == SignKind.LateReflection && !frame.Feel.ReduceMotion &&
            OpenFloor.TryFindCrystal(frame.Chunks, sign.Place, out MapProp crystal))
        {
            ReflectionSign.Draw(batch, in sign, in crystal, echo, in views, art);
        }
    }

    /// <summary>Draws the eyes, which shine over the light map.</summary>
    public static void DrawGlints(in WorldFrame frame, GeometryBatch batch, in DreadView dread)
    {
        Sign sign = dread.Sign;
        if (sign.Kind != SignKind.Eyes)
        {
            return;
        }

        batch.Begin(frame.ViewProj);
        EyesSign.Draw(batch, in sign, WildPixels.Of(batch), frame.Feel.ReduceMotion || frame.Feel.ReduceFlashes, 1f);
        batch.End();
    }
}
