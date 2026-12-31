// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.VectorArt.Animation.Compiled;

/// <summary>One dress of a rig: what it draws, what of that the Low preset keeps, and the lights it carries in it.</summary>
/// <param name="Shapes">Every shape of the dress.</param>
/// <param name="LowShapes">The shapes without the passing ones (sparks, drops).</param>
/// <param name="Lights">The lights carried in it.</param>
public sealed record CompiledRigDress(CompiledVectorShape[] Shapes, CompiledVectorShape[] LowShapes, CompiledRigLight[] Lights);
