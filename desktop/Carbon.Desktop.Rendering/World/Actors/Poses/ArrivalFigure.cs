// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>What a presenter needs to draw one monster that is arriving or rearing.</summary>
/// <param name="Frame">How the figure stands.</param>
/// <param name="Ground">The ground point it arrives at.</param>
/// <param name="Clip">A clip it plays instead of its own, or <see langword="null"/>.</param>
/// <param name="ClipProgress">Where that clip stands, 0 to 1.</param>
internal readonly record struct ArrivalFigure(ArrivalFrame Frame, Vector2 Ground, string? Clip, float ClipProgress);
