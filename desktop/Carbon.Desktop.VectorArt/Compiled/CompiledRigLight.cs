// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compiled;

/// <summary>A light a creature carries on its body, from the <c>lights</c> of its rig file.</summary>
/// <param name="Offset">Offset from the feet in design units, with the rig facing east.</param>
/// <param name="Radius">Attenuation radius in world units.</param>
/// <param name="Color">Additive glow colour.</param>
/// <param name="Intensity">Glow brightness factor.</param>
/// <param name="BreathSeconds">Seconds of one slow swell and fade; 0 for a steady light.</param>
/// <param name="WindupScale">What the intensity is multiplied by through an attack wind-up.</param>
public readonly record struct CompiledRigLight(
    Vector2 Offset,
    float Radius,
    ColorRgba Color,
    float Intensity,
    float BreathSeconds,
    float WindupScale);
