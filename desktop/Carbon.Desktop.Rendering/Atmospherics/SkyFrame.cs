// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>What the draw calls of one frame read of the sky, the preset and the player's settings.</summary>
/// <param name="Time">Animation clock in seconds.</param>
/// <param name="Night">How far into night, 0 to 1.</param>
/// <param name="NightDepth">How deep the night is, whatever the moon, 0 to 1.</param>
/// <param name="Rain">How hard it rains, 0 to 1.</param>
/// <param name="SnowShare">How much of what falls is snow, 0 to 1.</param>
/// <param name="BloodMoon">How red the moon is, 0 to 1.</param>
/// <param name="Moon">The lunar phase.</param>
/// <param name="Gloom">How much lamps and glows show, 0 to 1.</param>
/// <param name="FlashAlpha">The opacity of the rectangle a thunderstorm flash lays over the view.</param>
/// <param name="Rich">The preset shows animals, shade and pools (Medium and up).</param>
/// <param name="ReduceFlashes">Flashes are softened and nothing blinks.</param>
/// <param name="ReduceMotion">Nothing darts or drifts, and rain and snow fall straight.</param>
/// <param name="FlockShare">How much of the birds' lands is under the middle of the view, 0 to 1.</param>
/// <param name="Ground">What the weather has left on the ground.</param>
/// <param name="Wind">The wind of the frame.</param>
internal readonly record struct SkyFrame(
    float Time,
    float Night,
    float NightDepth,
    float Rain,
    float SnowShare,
    float BloodMoon,
    MoonPhase Moon,
    float Gloom,
    byte FlashAlpha,
    bool Rich,
    bool ReduceFlashes,
    bool ReduceMotion,
    WindField Wind,
    float FlockShare = 0f,
    GroundWeather Ground = default);
