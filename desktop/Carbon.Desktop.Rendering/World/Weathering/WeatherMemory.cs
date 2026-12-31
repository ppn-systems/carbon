// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// The <see cref="GroundWeather"/> of each kind of world the hero has been told the sky of. The first word about a sky
/// after the hero enters its land decides what they find: under rain the land is full of it, under a clear sky it is as
/// it was left, and a land never seen is dry. The lands the hero is not in dry under a clear sky.
/// </summary>
/// <param name="past">A weather that has been, set instead of what the first word would say; only for captures.</param>
internal sealed class WeatherMemory(WeatherPast? past = null)
{
    private static readonly int s_kinds = Enum.GetValues<WorldKind>().Length;

    private readonly Land[] _lands = NewLands();
    private WorldKind _kind = WorldKind.Overworld;

    /// <summary>Gets what lies on the land the hero stands in.</summary>
    public GroundWeather Now => _lands[(int)_kind].Weather;

    /// <summary>
    /// One frame. <paramref name="rain"/> is what the server says of the world the hero stands in, or
    /// <see langword="null"/> while it has not spoken of it.
    /// </summary>
    /// <param name="kind">The kind of world the hero stands in.</param>
    /// <param name="rain">How hard it rains there, 0..1.</param>
    /// <param name="seconds">Real seconds since the last frame.</param>
    /// <param name="hour">The hour of the day.</param>
    /// <param name="night">Whether it is night, as the world says.</param>
    public void Advance(WorldKind kind, float? rain, float seconds, float hour, bool night)
    {
        if (kind != _kind)
        {
            _kind = kind;
            _lands[(int)kind].Rain = 0f; // the sky of the world left behind is not this one's
            _lands[(int)kind].Heard = false;
        }

        ref Land here = ref _lands[(int)kind];
        if (rain is float said)
        {
            if (!here.Heard)
            {
                here.Heard = true;
                here.Weather = this.Arrival(in here, said, hour, night);
                here.Visited = true;
            }

            here.Rain = said;
        }

        for (int i = 0; i < _lands.Length; i++)
        {
            _lands[i].Weather = _lands[i].Weather.After(seconds, i == (int)kind ? _lands[i].Rain : 0f, hour, night);
        }
    }

    private GroundWeather Arrival(in Land land, float rain, float hour, bool night)
    {
        if (!land.Visited && past is { } before)
        {
            return GroundWeather.Dry
                .After(before.RainSeconds, GroundWeather.OrdinaryRain, hour, night)
                .After(before.SinceSeconds, 0f, hour, night);
        }

        return rain > 0f ? GroundWeather.Soaked : land.Weather;
    }

    private static Land[] NewLands()
    {
        Land[] lands = new Land[s_kinds];
        for (int i = 0; i < lands.Length; i++)
        {
            lands[i].Weather = GroundWeather.Dry;
        }

        return lands;
    }

    private struct Land
    {
        public GroundWeather Weather;
        public float Rain;
        public bool Heard;
        public bool Visited;
    }
}
