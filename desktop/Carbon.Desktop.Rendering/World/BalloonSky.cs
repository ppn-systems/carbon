// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World;

/// <summary>What the sky and the player's settings ask of a moored balloon.</summary>
/// <param name="Time">The animation time in seconds.</param>
/// <param name="Night">How dark it is, 0 by day and 1 at midnight.</param>
/// <param name="Rain">The rain intensity.</param>
/// <param name="Still">Whether nothing moves.</param>
/// <param name="Steady">Whether nothing flickers.</param>
internal readonly record struct BalloonSky(float Time, float Night, float Rain, bool Still, bool Steady);
