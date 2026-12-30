// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.Atmospherics.Weather;

/// <summary>What the wild things need to know about one frame.</summary>
/// <param name="Time">Animation clock in seconds.</param>
/// <param name="Rich">The preset shows animals, shade and pools (Medium and up).</param>
/// <param name="Submerged">The player is under water.</param>
/// <param name="Min">View top-left in world units.</param>
/// <param name="Max">View bottom-right in world units.</param>
/// <param name="Player">The local player.</param>
internal readonly record struct WildsFrame(float Time, bool Rich, bool Submerged, Vector2 Min, Vector2 Max, Vector2 Player);
