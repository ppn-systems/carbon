// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Silk.NET.Core.Contexts;
using Silk.NET.OpenGL;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// A <see cref="GL"/> with no driver that keeps what a frame hands to it: every vertex and index upload, and every draw
/// call with the texture it draws. So a frame is one hash over every pass, in order, also the passes a window opens itself.
/// </summary>
internal static unsafe class FrameRecorder
{
    private const uint ArrayBuffer = 0x8892;
    private const uint ElementArrayBuffer = 0x8893;

    private static readonly StubContext s_context = new();
    private static readonly GL s_gl = new(s_context);

    [ThreadStatic]
    private static IncrementalHash? s_hash;

    [ThreadStatic]
    private static uint s_textures;

    [ThreadStatic]
    private static uint s_bound;

    [ThreadStatic]
    private static int s_draws;

    /// <summary>Creates the GL of one stage; its textures are numbered from one, so a record names them alike every run.</summary>
    public static GL Create()
    {
        s_textures = 0;
        s_bound = 0;
        return s_gl;
    }

    /// <summary>Runs <paramref name="draw"/> and returns the draw calls it made and a hash over everything they drew.</summary>
    public static string Record(Action draw)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        s_hash = hash;
        s_draws = 0;
        try
        {
            draw();
            return $"{s_draws} {Convert.ToHexString(hash.GetHashAndReset(), 0, 8)}";
        }
        finally
        {
            s_hash = null;
        }
    }

    private static void Upload(uint target, nint size, void* data)
    {
        if (s_hash is { } hash && data is not null && (target == ArrayBuffer || target == ElementArrayBuffer))
        {
            hash.AppendData(new ReadOnlySpan<byte>(data, checked((int)size)));
        }
    }

    [UnmanagedCallersOnly]
    private static void BufferData(uint target, nint size, void* data, uint usage)
    {
        _ = usage;
        Upload(target, size, data);
    }

    [UnmanagedCallersOnly]
    private static void BufferSubData(uint target, nint offset, nint size, void* data)
    {
        _ = offset;
        Upload(target, size, data);
    }

    [UnmanagedCallersOnly]
    private static void GenTextures(int count, uint* names)
    {
        for (int i = 0; i < count; i++)
        {
            names[i] = ++s_textures;
        }
    }

    [UnmanagedCallersOnly]
    private static void BindTexture(uint target, uint texture)
    {
        _ = target;
        s_bound = texture;
    }

    [UnmanagedCallersOnly]
    private static void DrawElements(uint mode, int count, uint type, void* indices)
    {
        _ = type;
        if (s_hash is { } hash)
        {
            s_draws++;
            Span<uint> call = [mode, (uint)count, s_bound, (uint)(nuint)indices];
            hash.AppendData(MemoryMarshal.AsBytes(call));
        }
    }

    [UnmanagedCallersOnly]
    private static void Succeed(uint handle, uint parameter, int* result) => *result = 1;

    // Shader and program names: zero would read as a failed creation.
    [UnmanagedCallersOnly]
    private static nint Named() => 1;

    [UnmanagedCallersOnly]
    private static nint Noop() => 0;

    private sealed class StubContext : INativeContext
    {
        public nint GetProcAddress(string proc, int? slot = null) => proc switch
        {
            "glGetShaderiv" or "glGetProgramiv" => (nint)(delegate* unmanaged<uint, uint, int*, void>)&Succeed,
            "glCreateShader" or "glCreateProgram" => (nint)(delegate* unmanaged<nint>)&Named,
            "glBufferData" => (nint)(delegate* unmanaged<uint, nint, void*, uint, void>)&BufferData,
            "glBufferSubData" => (nint)(delegate* unmanaged<uint, nint, nint, void*, void>)&BufferSubData,
            "glGenTextures" => (nint)(delegate* unmanaged<int, uint*, void>)&GenTextures,
            "glBindTexture" => (nint)(delegate* unmanaged<uint, uint, void>)&BindTexture,
            "glDrawElements" => (nint)(delegate* unmanaged<uint, int, uint, void*, void>)&DrawElements,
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
