// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Props;

namespace Carbon.Desktop.VectorArt.Rendering.Props;

/// <summary>The light a prop gives off at night, if its art says so.</summary>
internal static class PropLights
{
    public static bool TryGet(
        in MapProp prop,
        IVectorArtLibrary? art,
        out Vector2 position,
        out float radius,
        out ColorRgba color,
        out float intensity)
    {
        if (art is not null &&
            art.TryGetProp((byte)prop.Type, out CompiledPropArt? propArt) &&
            propArt.Light is { } lightCfg &&
            IsLit(in prop, propArt, lightCfg))
        {
            float scale = (prop.Radius > 0.1f ? prop.Radius : propArt.DesignRadius) / propArt.DesignRadius;
            position = prop.WorldPosition + (lightCfg.Offset * scale);
            radius = lightCfg.Radius * Math.Clamp(scale, 0.8f, 1.3f);
            color = lightCfg.Colors[propArt.SelectVariantIndex(PropStance.SeedOf(in prop), out _) % lightCfg.Colors.Count];
            intensity = lightCfg.Intensity;
            return true;
        }

        position = default;
        radius = 0f;
        color = default;
        intensity = 0f;
        return false;
    }

    // A light marked rare only is that of the rare variant.
    private static bool IsLit(in MapProp prop, CompiledPropArt art, CompiledPropLight light)
    {
        if (!light.RareOnly)
        {
            return true;
        }

        _ = art.SelectVariantIndex(PropStance.SeedOf(in prop), out bool isRare);
        return isRare;
    }
}
