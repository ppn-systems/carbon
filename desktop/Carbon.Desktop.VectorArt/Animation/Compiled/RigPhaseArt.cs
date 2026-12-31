// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Animation.Compiled;

/// <summary>One boss phase of a rig, compiled once so that drawing it costs nothing extra.</summary>
/// <param name="Shapes">The shapes with the phase palette and the phase's tagged shapes.</param>
/// <param name="LowShapes">The shapes with the phase palette only, for the Low preset.</param>
/// <param name="EyeGlow">Colour of the painted eye glow.</param>
public sealed record RigPhaseArt(CompiledVectorShape[] Shapes, CompiledVectorShape[] LowShapes, ColorRgba EyeGlow);
