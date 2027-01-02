// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Rendering.World.Actors.Clouds;

/// <summary>The colours of a flyer's cloud in one light.</summary>
/// <param name="Glint">The brightest edge, just inside the line on the side of the light.</param>
/// <param name="Lit">The bright rim and crests, toward the upper left.</param>
/// <param name="Body">The lit body.</param>
/// <param name="Shade">The shade of a puff.</param>
/// <param name="Deep">The deep shade under the base.</param>
/// <param name="Rim">The line around it, which tells it from snow.</param>
internal readonly record struct CloudShades(ColorRgba Glint, ColorRgba Lit, ColorRgba Body, ColorRgba Shade, ColorRgba Deep, ColorRgba Rim);
