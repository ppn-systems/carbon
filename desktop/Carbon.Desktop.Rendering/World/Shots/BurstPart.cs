// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>One rectangle of a burst in art pixels from its middle.</summary>
internal readonly record struct BurstPart(int X, int Y, int Width, int Height, ColorRgba Colour);
