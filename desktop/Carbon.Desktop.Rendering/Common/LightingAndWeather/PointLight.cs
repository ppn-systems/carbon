// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Common.LightingAndWeather;

/// <summary>A point light: drawn additively after the ambient darkening, so lights glow at night.</summary>
/// <param name="Position">World position.</param>
/// <param name="Radius">Reach in world pixels.</param>
/// <param name="Color">Light colour.</param>
/// <param name="Intensity">0..1 brightness.</param>
/// <param name="Coreless">Without the bright middle, so a figure standing in it is not veiled (the light without a light map).</param>
/// <param name="Unnaming">Shows a shape without naming it: a monster standing in it gets no name plate for that.</param>
internal readonly record struct PointLight(Vector2 Position, float Radius, ColorRgba Color, float Intensity, bool Coreless = false, bool Unnaming = false);
