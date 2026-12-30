// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Common.LightingAndWeather;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// When a place under an eave or a crown lets a drop go: every 0.9 to 1.6 s while it rains, then ever more seldom until
/// the roof or the leaves have run dry. A pure function of time, place and how long ago the rain ended.
/// </summary>
internal static class DripTimetable
{
    public const float FallSeconds = 0.35f;
    public const float SplashSeconds = 0.2f;
    public const float CrownSeconds = 45f;
    public const float EaveSeconds = 90f;

    private const float Quickest = 0.9f;
    private const float Slowest = 1.6f;
    private const float Sparsest = 5f;

    /// <summary>
    /// Gets how long ago the drop now in flight at the place <paramref name="seed"/> was let go, if one is.
    /// </summary>
    /// <param name="time">The animation clock in seconds.</param>
    /// <param name="seed">What makes the place its own.</param>
    /// <param name="sinceRain">Seconds since it last rained.</param>
    /// <param name="driesIn">After how many seconds without rain the place drips no more.</param>
    /// <param name="age">Seconds since the drop was let go.</param>
    public static bool TryGetDrop(float time, uint seed, float sinceRain, float driesIn, out float age)
    {
        age = 0f;
        if (!(sinceRain < driesIn))
        {
            return false;
        }

        float period = float.Lerp(Quickest, Slowest, WeatherHash.Share((int)seed, 0, 21u));
        float turns = (time / period) + WeatherHash.Share((int)seed, 0, 22u);
        int turn = (int)turns;

        // Only one turn in so many lets a drop go once the rain has stopped, so the pauses grow.
        int every = 1 + (int)((Sparsest - 1f) * sinceRain / driesIn);
        if ((turn + (int)(seed % 7u)) % every != 0)
        {
            return false;
        }

        age = (turns - turn) * period;
        return age < FallSeconds + SplashSeconds;
    }
}
