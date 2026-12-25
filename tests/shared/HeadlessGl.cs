// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.InteropServices;
using Silk.NET.Core.Contexts;
using Silk.NET.OpenGL;

namespace Carbon.Testing;

/// <summary>A Silk <see cref="GL"/> with no driver behind it: every call does nothing, and shaders compile and link.</summary>
internal static unsafe class HeadlessGl
{
    private static readonly StubContext s_context = new();

    [ThreadStatic]
    private static bool s_capturing;

    [ThreadStatic]
    private static byte[]? s_upload;

    public static GL Create() => new(s_context);

    /// <summary>Runs <paramref name="upload"/> and returns the last RGBA8 pixels it handed to a texture on this thread.</summary>
    public static byte[] CapturePixels(Action upload)
    {
        s_capturing = true;
        s_upload = null;
        try
        {
            upload();
            return s_upload ?? throw new InvalidOperationException("No RGBA8 texture upload was made.");
        }
        finally
        {
            s_capturing = false;
            s_upload = null;
        }
    }

    // Copies the pixels only while a test asks for them, so that allocation tests count nothing of this.
    [UnmanagedCallersOnly]
    private static void Upload(uint target, int level, int x, int y, uint width, uint height, uint format, uint type, byte* pixels)
    {
        _ = (target, level, x, y);
        if (s_capturing && format == (uint)PixelFormat.Rgba && type == (uint)PixelType.UnsignedByte)
        {
            s_upload = new ReadOnlySpan<byte>(pixels, checked((int)(width * height * 4))).ToArray();
        }
    }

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

    // GL_FRAMEBUFFER_COMPLETE, so an off-screen target can be created.
    [UnmanagedCallersOnly]
    private static int Complete(int target)
    {
        _ = target;
        return 0x8CD5;
    }

    private sealed class StubContext : INativeContext
    {
        public nint GetProcAddress(string proc, int? slot = null) => proc switch
        {
            "glGetShaderiv" or "glGetProgramiv" => (nint)(delegate* unmanaged<uint, uint, int*, void>)&Succeed,
            "glCheckFramebufferStatus" => (nint)(delegate* unmanaged<int, int>)&Complete,
            "glCreateShader" or "glCreateProgram" => (nint)(delegate* unmanaged<nint>)&Named,
            "glTexSubImage2D" => (nint)(delegate* unmanaged<uint, int, int, int, uint, uint, uint, uint, byte*, void>)&Upload,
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
