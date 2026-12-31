// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Common.LightingAndWeather;

/// <summary>The choice a mark of the weather makes by where it lies, the same in every frame.</summary>
internal static class WeatherHash
{
    public static uint Of(int x, int y, uint salt)
    {
        unchecked
        {
            uint h = ((uint)x * 374761393u) ^ ((uint)y * 668265263u) ^ (salt * 2654435761u);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }

    /// <summary>The same choice as a number from 0 up to 1.</summary>
    public static float Share(int x, int y, uint salt) => (Of(x, y, salt) >> 8) / 16777216f;
}
