// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Structures.Lighting;

/// <summary>The light a structure gives off.</summary>
/// <param name="Offset">Where it sits from the top-left corner of its tile, on the 32-unit tile of the art.</param>
/// <param name="Radius">Reach in world units.</param>
/// <param name="Intensity">0..1 brightness.</param>
/// <param name="Color">Light colour.</param>
/// <param name="Flicker">How far it flickers, as a share of its radius and brightness.</param>
internal readonly record struct StationLight(Vector2 Offset, float Radius, float Intensity, ColorRgba Color, float Flicker);
