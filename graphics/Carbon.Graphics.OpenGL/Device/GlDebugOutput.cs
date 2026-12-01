// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Silk.NET.Core.Native;
using Silk.NET.OpenGL;

namespace Carbon.Graphics.OpenGL.Device;

/// <summary>
/// Debug-build diagnostics: logs every GL error the driver reports through <c>KHR_debug</c>, synchronously and with the
/// managed stack, so the failing call site is known instead of a once-per-frame <c>glGetError</c> poll. The game
/// window enables it in Debug builds only (it needs a debug context to be reliable).
/// </summary>
public static class GlDebugOutput
{
    // Kept in a static so the delegate the driver calls back into is never collected.
    private static readonly DebugProc s_callback = OnMessage;

    /// <summary>Installs the error logger when the driver exposes <c>GL_KHR_debug</c>; otherwise does nothing.</summary>
    /// <param name="gl">The OpenGL API of the current context.</param>
    /// <returns><see langword="true"/> when the logger was installed.</returns>
    public static unsafe bool TryEnable(GL gl)
    {
        ArgumentNullException.ThrowIfNull(gl);
        if (!gl.IsExtensionPresent("GL_KHR_debug"))
        {
            return false;
        }

        gl.Enable(EnableCap.DebugOutput);
        gl.Enable(EnableCap.DebugOutputSynchronous);
        gl.DebugMessageCallback(s_callback, null);
        return true;
    }

    private static void OnMessage(GLEnum source, GLEnum type, int id, GLEnum severity, int length, nint message, nint userParam)
    {
        if (type == GLEnum.DebugTypeError)
        {
            Console.WriteLine($"[OpenGL Debug] {SilkMarshal.PtrToString(message)}{Environment.NewLine}{Environment.StackTrace}");
        }
    }
}
