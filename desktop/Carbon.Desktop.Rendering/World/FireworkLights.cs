// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;

namespace Carbon.Desktop.Rendering.World;

/// <summary>The light each burst in the sky gives the ground (<see cref="FireworkShape.Light"/>).</summary>
internal static class FireworkLights
{
    /// <summary>Most fireworks read in a frame.</summary>
    public const int Shots = 24;

    public static void Collect(List<PointLight> lights, IWorldReadModel world)
    {
        Span<FireworkView> shots = stackalloc FireworkView[Shots];
        int count = world.Season.CopyFireworks(shots);
        for (int i = 0; i < count; i++)
        {
            float strength = FireworkShape.Light(shots[i].AgeSeconds);
            if (strength > 0f)
            {
                lights.Add(new PointLight(shots[i].Position, FireworkShape.LightRadius, FireworkRenderer.LightColour(shots[i].Kind), strength));
            }
        }
    }
}
