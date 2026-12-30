// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.Atmospherics.Weather;

/// <summary>A place in the world where something lives, and the seed that makes it itself.</summary>
/// <param name="Position">World position.</param>
/// <param name="Seed">Stable per place.</param>
internal readonly record struct WildSpot(Vector2 Position, uint Seed);
