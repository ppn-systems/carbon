// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>What the particles of one frame are drawn for.</summary>
/// <param name="Time">Animation clock in seconds.</param>
/// <param name="View">The part of the world the camera shows.</param>
/// <param name="Quality">The graphics preset.</param>
/// <param name="Night">How dark it is: 0 at noon, 1 at midnight.</param>
/// <param name="Rain">How hard it rains: falling snow takes the place of a biome's own flakes.</param>
/// <param name="Opacity">Outdoor visibility, 1 outdoors and 0 indoors.</param>
/// <param name="ReduceMotion">Half as many, half as fast.</param>
/// <param name="ReduceFlashes">Embers hold their light.</param>
/// <param name="Wind">The wind of the frame.</param>
/// <param name="LeafWind">The wind that carries leaves and petals.</param>
internal readonly record struct ParticleScene(
    float Time, RectangleF View, GraphicsQuality Quality, float Night, float Rain, float Opacity, bool ReduceMotion, bool ReduceFlashes, WindField Wind, WindField LeafWind);
