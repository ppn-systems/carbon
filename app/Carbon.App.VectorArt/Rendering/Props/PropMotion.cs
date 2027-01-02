// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.App.VectorArt.Rendering.Props;

/// <summary>How a standing prop is moved this frame.</summary>
/// <param name="Shake">How far it is shaken from its place.</param>
/// <param name="SwayX">How far the top of low vegetation is pushed sideways.</param>
/// <param name="ScaleY">How far it is pressed down, 1 when it is not.</param>
internal readonly record struct PropMotion(Vector2 Shake, float SwayX, float ScaleY);
