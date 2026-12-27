// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using Silk.NET.OpenGL;

namespace Carbon.Graphics.OpenGL.Device;

/// <summary>
/// The once-per-frame <c>glGetError</c> poll of a Debug build, which reports an error on a driver that
/// <see cref="GlDebugOutput"/> cannot hook too. Every build compiles it, so a Release build finds its faults; only a
/// Debug caller runs it.
/// </summary>
public static class GlFrameErrors
{
    /// <summary>Logs the pending GL error, if there is one.</summary>
    /// <param name="gl">The OpenGL API of the current context.</param>
    [Conditional("DEBUG")]
    public static void Report(GL gl)
    {
        ArgumentNullException.ThrowIfNull(gl);
        GLEnum error = gl.GetError();
        if (error != GLEnum.NoError)
        {
            Console.WriteLine($"[OpenGL Error] {error}");
        }
    }
}
