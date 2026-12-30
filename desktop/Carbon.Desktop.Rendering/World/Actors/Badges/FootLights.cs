// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;

namespace Carbon.Desktop.Rendering.World.Actors.Badges;

/// <summary>
/// The foot lights of a frame: only so many are lit, and those of the monsters farthest from the hero go first, so that
/// the lights added under the ground stay few. Allocation-free once grown.
/// </summary>
internal sealed class FootLights
{
    /// <summary>The most foot lights lit at once: with the torches and the landmarks, under two dozen added lights.</summary>
    public const int Most = 14;

    private readonly List<PointLight> _lights = new(64);

    /// <summary>Forgets the last frame.</summary>
    public void Clear() => _lights.Clear();

    /// <summary>Takes one.</summary>
    public void Add(in PointLight light) => _lights.Add(light);

    /// <summary>Adds the nearest to <paramref name="lights"/>.</summary>
    public void HandNearestTo(List<PointLight> lights, Vector2 hero)
    {
        while (_lights.Count > Most)
        {
            int farthest = 0;
            float distance = -1f;
            for (int i = 0; i < _lights.Count; i++)
            {
                float here = Vector2.DistanceSquared(_lights[i].Position, hero);
                if (here > distance)
                {
                    farthest = i;
                    distance = here;
                }
            }

            _lights[farthest] = _lights[^1];
            _lights.RemoveAt(_lights.Count - 1);
        }

        lights.AddRange(_lights);
    }
}
