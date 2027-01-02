// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.World.Underground;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class NearestLightsTests
{
    private const int Most = 4;
    private const float Band = 64f;

    [Fact]
    public void Keep_MoreLightsThanTheCap_KeepsTheNearestAndDimsTheLastByTheirDistanceFromTheCut()
    {
        List<PointLight> lights = [At(400f), At(10f), At(168f), At(100f), At(200f), At(20f)];

        NearestLights.Keep(lights, Vector2.Zero, Most, Band);

        // The cut is the fifth nearest, at 200: the light at 168 is half a band inside it.
        lights.Select(l => l.Position.X).Should().BeEquivalentTo([10f, 20f, 100f, 168f]);
        lights.Single(l => l.Position.X == 168f).Intensity.Should().Be(0.5f);
        lights.Single(l => l.Position.X == 100f).Intensity.Should().Be(1f);
    }

    [Fact]
    public void Keep_AsTheCentreWalks_NoLightAppearsOrGoesAtOnce()
    {
        float[] places = [-300f, -180f, -90f, -20f, 40f, 130f, 210f, 330f, 420f];
        Dictionary<float, float> last = [];
        for (float x = -200f; x <= 300f; x += 1f)
        {
            List<PointLight> lights = [.. places.Select(At)];
            NearestLights.Keep(lights, new Vector2(x, 0f), Most, Band);
            foreach (float place in places)
            {
                float now = lights.Where(l => l.Position.X == place).Sum(l => l.Intensity);
                if (x > -200f)
                {
                    now.Should().BeApproximately(last[place], 0.05f, "a step of one unit at {0} moves no light far", x);
                }

                last[place] = now;
            }
        }
    }

    [Fact]
    public void Keep_NoMoreLightsThanTheCap_LeavesThemAsTheyAre()
    {
        List<PointLight> lights = [At(500f), At(10f)];

        NearestLights.Keep(lights, Vector2.Zero, Most, Band);

        lights.Should().Equal(At(500f), At(10f));
    }

    private static PointLight At(float x) => new(new Vector2(x, 0f), 50f, new ColorRgba(255, 255, 255), 1f);
}
