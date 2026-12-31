// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compiled;

/// <summary>
/// Pre-compiled point light configuration emitted by luminescent world props such as crystals and shrines.
/// </summary>
/// <param name="Offset">Local offset from prop world origin.</param>
/// <param name="Radius">Attenuation radius in world units.</param>
/// <param name="Colors">Additive glow color of each palette variant.</param>
/// <param name="Intensity">Glow brightness factor.</param>
/// <param name="RareOnly">Whether the light only activates when the rare final palette variant is chosen.</param>
public readonly record struct CompiledPropLight(
    Vector2 Offset,
    float Radius,
    IReadOnlyList<ColorRgba> Colors,
    float Intensity,
    bool RareOnly);
