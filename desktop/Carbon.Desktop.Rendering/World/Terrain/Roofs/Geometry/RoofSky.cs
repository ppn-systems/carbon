// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Common.LightingAndWeather;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

/// <summary>What the sky has done to one roof.</summary>
/// <param name="Snowed">It stands in a snow land, so snow lies on it.</param>
/// <param name="Wet">How wet it is, 0..1; never where it snows.</param>
/// <param name="Fresh">How much fresh snow closes the bare runs at its eaves and gables, 0..1.</param>
/// <param name="Wind">The wind that carries the smoke of its chimney.</param>
internal readonly record struct RoofSky(bool Snowed, WindField Wind, float Wet = 0f, float Fresh = 0f);
