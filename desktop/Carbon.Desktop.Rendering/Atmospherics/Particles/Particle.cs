// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>One particle at a moment: where it is in the world, its cells and its colour.</summary>
/// <param name="Position">The upper left corner of its first cell, before it is snapped to the grid.</param>
/// <param name="Shape">The cells it covers.</param>
/// <param name="Color">Its colour, with the fade of its life.</param>
/// <param name="Pick">A number in [0, 1) that is the mote's own, whatever the view.</param>
internal readonly record struct Particle(Vector2 Position, MoteShape Shape, ColorRgba Color, float Pick);
