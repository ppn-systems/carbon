// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Desktop.Abstractions.Configuration.Settings;

/// <summary>
/// Picks the integer down-scale the world renders at in pixel-art mode (ADR-051). Scale 1 means full resolution, which
/// is exactly the ADR-041 path.
/// </summary>
public static class PixelArtPolicy
{
    /// <summary>The window height that maps to a scale of 1 before rounding: Auto yields about one scale step per 360 rows.</summary>
    public const int ReferenceHeight = 360;

    /// <summary>The smallest scale Auto picks. Below 2 the mode would not look pixelated.</summary>
    public const int MinimumAutoScale = 2;

    /// <summary>The smallest scale a player can choose.</summary>
    public const int SmallestChoice = 2;

    /// <summary>The largest scale a player can choose.</summary>
    public const int LargestChoice = 4;

    /// <summary>Gets whether a player can choose <paramref name="scale"/>.</summary>
    public static bool IsOffered(int scale) => scale is >= SmallestChoice and <= LargestChoice;

    /// <summary>Gets the Auto scale for a window of <paramref name="windowHeight"/> pixels: <c>max(2, round(h / 360))</c>.</summary>
    /// <param name="windowHeight">Window height in pixels.</param>
    /// <returns>An integer scale of at least 2 (720p → 2, 1080p → 3, 2160p → 6).</returns>
    public static int AutoScale(int windowHeight) =>
        Math.Max(MinimumAutoScale, (int)Math.Round(windowHeight / (double)ReferenceHeight, MidpointRounding.AwayFromZero));

    /// <summary>Gets the effective scale: 1 when pixel mode is off, else the saved choice, else Auto.</summary>
    /// <param name="enabled">Whether pixel-art mode is on.</param>
    /// <param name="choice">The saved scale (<see langword="null"/> = auto).</param>
    /// <param name="windowHeight">Window height in pixels.</param>
    /// <returns>The integer down-scale to render the world at.</returns>
    public static int Resolve(bool enabled, int? choice, int windowHeight)
    {
        if (!enabled)
        {
            return 1;
        }

        return choice is { } scale ? scale : AutoScale(windowHeight);
    }

    /// <summary>Parses a <c>pixel_scale</c> setting value: <c>auto</c>, <c>2</c>, <c>3</c> or <c>4</c>.</summary>
    /// <param name="value">The setting text.</param>
    /// <param name="choice">The parsed scale, or <see langword="null"/> for auto.</param>
    /// <returns><see langword="true"/> for a recognised value; <see langword="false"/> otherwise.</returns>
    public static bool TryParseScale(string? value, out int? choice)
    {
        string text = value?.Trim().ToLowerInvariant() ?? string.Empty;
        if (text is "auto")
        {
            choice = null;
            return true;
        }

        if (text.Length == 1 && IsOffered(text[0] - '0'))
        {
            choice = text[0] - '0';
            return true;
        }

        choice = null;
        return false;
    }

    /// <summary>Gets the setting text for a scale choice.</summary>
    /// <param name="choice">The scale (<see langword="null"/> = auto).</param>
    /// <returns><c>auto</c>, <c>2</c>, <c>3</c> or <c>4</c>.</returns>
    public static string ToSettingValue(int? choice) => choice is { } scale ? scale.ToString(CultureInfo.InvariantCulture) : "auto";

    /// <summary>Gets the size of the low-resolution scene target for a viewport: each side divided by the scale, at least 1.</summary>
    /// <param name="viewportWidth">Viewport width in pixels.</param>
    /// <param name="viewportHeight">Viewport height in pixels.</param>
    /// <param name="pixelScale">The integer down-scale (1 = full resolution).</param>
    /// <returns>The target width and height in pixels.</returns>
    public static (int Width, int Height) SceneSize(int viewportWidth, int viewportHeight, int pixelScale)
    {
        int scale = Math.Max(1, pixelScale);
        return (Math.Max(1, viewportWidth / scale), Math.Max(1, viewportHeight / scale));
    }

    /// <summary>Gets the minimum stroke width in world units: one low-resolution pixel, <c>scale / zoom</c>.</summary>
    /// <param name="pixelScale">The integer down-scale.</param>
    /// <param name="zoom">The camera zoom (full-resolution pixels per world unit).</param>
    /// <returns>The minimum width in world units, or zero when the zoom is not positive.</returns>
    public static float MinLineWorldWidth(int pixelScale, float zoom) => zoom > 0f ? pixelScale / zoom : 0f;
}
