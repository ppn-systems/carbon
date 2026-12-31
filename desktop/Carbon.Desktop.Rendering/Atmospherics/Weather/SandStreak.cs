// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Atmospherics.Weather;

/// <summary>A run of sand in one row of art pixels, broken once.</summary>
/// <param name="Position">Where its first cell stands.</param>
/// <param name="Lead">Cells before the break.</param>
/// <param name="Gap">Cells of the break.</param>
/// <param name="Tail">Cells after the break.</param>
/// <param name="Color">Its colour, with the fade of its life.</param>
internal readonly record struct SandStreak(Vector2 Position, int Lead, int Gap, int Tail, ColorRgba Color);
