// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Common.LightingAndWeather;

namespace Carbon.Desktop.Rendering.World.Flight.Balloon;

/// <summary>What the sky and the player's settings ask of a moored balloon.</summary>
/// <param name="Time">The animation time in seconds.</param>
/// <param name="Night">How dark it is, 0 by day and 1 at midnight.</param>
/// <param name="Still">Whether nothing moves.</param>
/// <param name="Steady">Whether nothing flickers.</param>
/// <param name="Wind">The wind of the frame.</param>
internal readonly record struct BalloonSky(float Time, float Night, bool Still, bool Steady, WindField Wind);
