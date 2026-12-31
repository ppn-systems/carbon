// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Flight.Moments;

/// <summary>How a flight ends.</summary>
/// <param name="Sweep">How far the closing clouds have swept past, 0 not yet to 1 gone.</param>
/// <param name="FilmAlpha">Opacity of the whole film.</param>
internal readonly record struct EndMoment(float Sweep, float FilmAlpha);
