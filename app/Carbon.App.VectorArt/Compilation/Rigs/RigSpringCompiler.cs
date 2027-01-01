// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Dtos;

namespace Carbon.App.VectorArt.Compilation.Rigs;

/// <summary>Compiles a spring of a rig's <c>secondary</c> motion; a part without one stays still.</summary>
internal static class RigSpringCompiler
{
    public static SecondaryMotionConfig Compile(CvgSpringDto? dto) =>
        dto is null ? default : new SecondaryMotionConfig(MathF.Max(0f, dto.Stiffness), MathF.Max(0f, dto.Damping), dto.VelocityGain);
}
