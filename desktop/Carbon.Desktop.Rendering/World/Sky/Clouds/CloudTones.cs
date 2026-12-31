// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky.Clouds;

/// <summary>The three values of a cloud: lit from the upper left, its body and its flat underside.</summary>
internal readonly record struct CloudTones(ColorRgba Lit, ColorRgba Body, ColorRgba Under);
