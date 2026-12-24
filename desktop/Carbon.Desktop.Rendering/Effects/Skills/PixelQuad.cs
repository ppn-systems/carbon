// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>One rectangle of an effect, in art pixels of the world grid.</summary>
internal readonly record struct PixelQuad(int X, int Y, int Width, int Height, ColorRgba Colour);
