// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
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

    [ThreadStatic]
    private static List<object>? s_frame;

    public static GL Create() => new(s_context);

    /// <summary>
    /// Runs <paramref name="upload"/> and returns the last pixels it handed to a texture on this thread: RGBA8, or one byte a
    /// texel for a coverage texture.
    /// </summary>
    public static byte[] CapturePixels(Action upload)
    {
        s_capturing = true;
        s_upload = null;
        try
        {
            upload();
            return s_upload ?? throw new InvalidOperationException("No texture upload was made.");
        }
        finally
        {
            s_capturing = false;
            s_upload = null;
        }
    }

    /// <summary>
    /// Runs <paramref name="frame"/> and returns, in order, each buffer upload (<see cref="BufferUpload"/>) and draw call
    /// (<see cref="Draw"/>) it sent from this thread.
    /// </summary>
    public static IReadOnlyList<object> CaptureDraws(Action frame)
    {
        List<object> sent = [];
        s_frame = sent;
        try
        {
            frame();
            return sent;
        }
        finally
        {
            s_frame = null;
        }
    }

    [UnmanagedCallersOnly]
    private static void BufferData(uint target, nint size, byte* data, uint usage)
    {
        _ = usage;
        if (s_frame is { } frame && data != null)
        {
            frame.Add(new BufferUpload(target, new ReadOnlySpan<byte>(data, checked((int)size)).ToArray()));
        }
    }

    [UnmanagedCallersOnly]
    private static void BufferSubData(uint target, nint offset, nint size, byte* data)
    {
        _ = offset;
        s_frame?.Add(new BufferUpload(target, new ReadOnlySpan<byte>(data, checked((int)size)).ToArray()));
    }

    [UnmanagedCallersOnly]
    private static void DrawElements(uint mode, uint count, uint type, nint indices)
    {
        _ = type;
        s_frame?.Add(new Draw(mode, count, indices));
    }

    [UnmanagedCallersOnly]
    private static void DrawArrays(uint mode, int first, uint count) => s_frame?.Add(new Draw(mode, count, first));

    // Copies the pixels only while a test asks for them, so that allocation tests count nothing of this.
    [UnmanagedCallersOnly]
    private static void Upload(uint target, int level, int x, int y, uint width, uint height, uint format, uint type, byte* pixels)
    {
        _ = (target, level, x, y);
        uint channels = format == (uint)PixelFormat.Rgba ? 4u : format == (uint)PixelFormat.Red ? 1u : 0u;
        if (s_capturing && channels != 0u && type == (uint)PixelType.UnsignedByte)
        {
            s_upload = new ReadOnlySpan<byte>(pixels, checked((int)(width * height * channels))).ToArray();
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

    /// <summary>Bytes handed to a vertex or index buffer.</summary>
    public sealed record BufferUpload(uint Target, byte[] Bytes);

    /// <summary>One draw call: its primitive, how many indices or vertices, and where they start.</summary>
    public sealed record Draw(uint Mode, uint Count, long Start);

    private sealed class StubContext : INativeContext
    {
        public nint GetProcAddress(string proc, int? slot = null) => proc switch
        {
            "glGetShaderiv" or "glGetProgramiv" => (nint)(delegate* unmanaged<uint, uint, int*, void>)&Succeed,
            "glCheckFramebufferStatus" => (nint)(delegate* unmanaged<int, int>)&Complete,
            "glCreateShader" or "glCreateProgram" => (nint)(delegate* unmanaged<nint>)&Named,
            "glBufferData" => (nint)(delegate* unmanaged<uint, nint, byte*, uint, void>)&BufferData,
            "glBufferSubData" => (nint)(delegate* unmanaged<uint, nint, nint, byte*, void>)&BufferSubData,
            "glDrawElements" => (nint)(delegate* unmanaged<uint, uint, uint, nint, void>)&DrawElements,
            "glDrawArrays" => (nint)(delegate* unmanaged<uint, int, uint, void>)&DrawArrays,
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
