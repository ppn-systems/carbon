// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

/// <summary>The three values of one material.</summary>
internal readonly record struct Material(ColorRgba Light, ColorRgba Mid, ColorRgba Dark);
