// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Silk.NET.Core.Contexts;
using Silk.NET.OpenGL;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>A Silk <see cref="GL"/> with no driver behind it: every call does nothing, and shaders compile and link.</summary>
internal static unsafe class HeadlessGl
{
    private static readonly StubContext s_context = new();

    public static GL Create() => new(s_context);

    [UnmanagedCallersOnly]
    private static void Succeed(uint handle, uint parameter, int* result)
    {
        _ = handle;
        _ = parameter;
        *result = 1;
    }

    // Shader and program names: zero would read as a failed creation.
    [UnmanagedCallersOnly]
    private static nint Named() => 1;

    [UnmanagedCallersOnly]
    private static nint Noop() => 0;

    // GL_FRAMEBUFFER_COMPLETE, so a render target can be made.
    [UnmanagedCallersOnly]
    private static nint Complete() => 0x8CD5;

    private sealed class StubContext : INativeContext
    {
        public nint GetProcAddress(string proc, int? slot = null) => proc switch
        {
            "glGetShaderiv" or "glGetProgramiv" => (nint)(delegate* unmanaged<uint, uint, int*, void>)&Succeed,
            "glCreateShader" or "glCreateProgram" => (nint)(delegate* unmanaged<nint>)&Named,
            "glCheckFramebufferStatus" => (nint)(delegate* unmanaged<nint>)&Complete,
            _ => (nint)(delegate* unmanaged<nint>)&Noop,
        };

        public bool TryGetProcAddress(string proc, out nint addr, int? slot = null)
        {
            addr = this.GetProcAddress(proc, slot);
            return true;
        }

        public void Dispose()
        {
        }
    }
}
