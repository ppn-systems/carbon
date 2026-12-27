// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Rendering.World.Sky;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>The light a whole film is painted in, taken once at its first frame.</summary>
/// <param name="Palette">The colours of the hour.</param>
/// <param name="Hour">The hour, which says where sun and moon stand.</param>
/// <param name="Moon">The phase of the moon.</param>
/// <param name="LampsLit">Whether lamps burn.</param>
internal readonly record struct FlightLight(SkyPalette Palette, float Hour, MoonPhase Moon, bool LampsLit);
