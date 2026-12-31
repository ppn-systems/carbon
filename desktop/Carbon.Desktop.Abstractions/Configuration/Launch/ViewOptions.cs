// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Abstractions.Configuration.Launch;

/// <summary>The window, the start of the world, the forced quality, the motion and the language.</summary>
public sealed record ViewOptions
{
    /// <summary>Gets the language the start forces (<c>CARBON_LANG=vi</c>); it wins over the saved one (ADR-023 D3).</summary>
    public string? Language { get; init; }

    /// <summary>
    /// Gets a forced window size in pixels (<c>CARBON_WINDOW_SIZE=WxH</c>, e.g. <c>1920x1080</c>). It overrides
    /// the saved display mode and size, is not fitted to the monitor and leaves the <c>window.</c> lines unwritten. The screenshot
    /// tool passes its <c>WIDTH</c> × <c>HEIGHT</c> so captures match that resolution.
    /// </summary>
    public (int Width, int Height)? WindowSize { get; init; }

    /// <summary>Gets the physical tile dimension in world units.</summary>
    public float TileSize { get; init; } = 32f;

    /// <summary>Gets the tile the camera starts on (<c>CARBON_FOCUS_TILE=x,y</c>).</summary>
    public (int X, int Y)? FocusTile { get; init; }

    /// <summary>
    /// Gets an optional biome to frame on start (<c>CARBON_FOCUS_BIOME</c>): the camera starts on the
    /// nearest representative tile of it (see <c>BiomeLocator</c>). An explicit focus tile wins.
    /// </summary>
    public BiomeKind? FocusBiome { get; init; }

    /// <summary>Gets a value indicating whether to start zoomed out for macro inspection.</summary>
    public bool MacroView { get; init; }

    /// <summary>Gets the initial in-game time of day hour [0..24).</summary>
    public float StartHour { get; init; } = 9f;

    /// <summary>Gets the real seconds per full in-game day cycle.</summary>
    public float DayLengthSeconds { get; init; } = 600f;

    /// <summary>Gets the optional atmosphere rain override (<c>rain</c> / <c>clear</c>).</summary>
    public bool? WeatherRainOverride { get; init; }

    /// <summary>Gets the weather the ground has had before the first frame (<c>CARBON_WEATHER_PAST=rain,since</c> in seconds).</summary>
    public WeatherPast? WeatherPast { get; init; }

    /// <summary>Gets the atmospheric time acceleration multiplier.</summary>
    public float TimeScale { get; init; } = 1f;

    /// <summary>
    /// Gets a forced graphics quality preset (<c>CARBON_GRAPHICS_QUALITY=low|medium|high</c>; screenshots and
    /// performance runs). It wins over the saved setting and the GPU default (ADR-041). Cosmetic only.
    /// </summary>
    public string? GraphicsQualityOverride { get; init; }

    /// <summary>
    /// Gets whether the menu backdrop moves (<c>CARBON_MENU_MOTION=0</c> holds it still, for players who prefer
    /// less motion; docs/art/menu-ui.md rule 15). On by default.
    /// </summary>
    public bool MenuMotion { get; init; } = true;
}
