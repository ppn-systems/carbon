// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Graphics.OpenGL.Device;

/// <summary>
/// Everything that differs between the profiles. A shader source and a call of <c>graphics/</c> keep to what both can
/// do; what only one has is asked here.
/// </summary>
public static class GraphicsProfileRules
{
    // The line directive makes a compile error name the line of the source, not of what was put before it.
    private const string CoreHeader = "#version 330 core\n#line 1\n";

    // ES has no default precision for a float in the fragment stage, and lowp for a sampler: positions in the world and
    // times lose their fraction below highp. A new sampler type is declared here (ShaderSourceGuardTests).
    private const string EsHeader = "#version 300 es\n" +
        "precision highp float;\n" +
        "precision highp int;\n" +
        "precision highp sampler2D;\n" +
        "#line 1\n";

    /// <summary>Gets what stands before the source of every stage: a source holds neither version nor default precision.</summary>
    public static string ShaderHeader(GraphicsProfile profile) => profile switch
    {
        GraphicsProfile.Core33 => CoreHeader,
        GraphicsProfile.Es30 => EsHeader,
        _ => throw new ArgumentOutOfRangeException(nameof(profile), profile, null),
    };

    /// <summary>Gets the major and minor version of the context the profile asks for.</summary>
    public static (int Major, int Minor) ContextVersion(GraphicsProfile profile) => profile switch
    {
        GraphicsProfile.Core33 => (3, 3),
        GraphicsProfile.Es30 => (3, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(profile), profile, null),
    };

    /// <summary>
    /// Gets whether <c>KHR_debug</c> is reached by the names <see cref="GlDebugOutput"/> calls; ES gives them a suffix.
    /// </summary>
    public static bool HasDebugOutput(GraphicsProfile profile) => profile == GraphicsProfile.Core33;
}
