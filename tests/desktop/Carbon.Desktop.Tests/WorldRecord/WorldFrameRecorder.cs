// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Silk.NET.Core.Contexts;
using Silk.NET.OpenGL;

namespace Carbon.Desktop.Tests.WorldRecord;

/// <summary>
/// A <see cref="GL"/> with no driver that keeps what a frame hands to it: every vertex and index upload, and every draw
/// call with the texture it draws, and also the state between them: uniforms, blending, viewport, clear and framebuffer.
/// </summary>
internal static unsafe class WorldFrameRecorder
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

    private static void State(uint tag, ReadOnlySpan<uint> words)
    {
        if (s_hash is { } hash)
        {
            Span<uint> head = [tag];
            hash.AppendData(MemoryMarshal.AsBytes(head));
            hash.AppendData(MemoryMarshal.AsBytes(words));
        }
    }

    private static uint Bits(float value) => BitConverter.SingleToUInt32Bits(value);

    [UnmanagedCallersOnly]
    private static void DrawArrays(uint mode, int first, uint count)
    {
        if (s_hash is not null)
        {
            s_draws++;
            State(1, [mode, (uint)first, count, s_bound]);
        }
    }

    [UnmanagedCallersOnly]
    private static void Uniform1I(int at, int a) => State(2, [(uint)at, (uint)a]);

    [UnmanagedCallersOnly]
    private static void Uniform1F(int at, float a) => State(3, [(uint)at, Bits(a)]);

    [UnmanagedCallersOnly]
    private static void Uniform2F(int at, float a, float b) => State(4, [(uint)at, Bits(a), Bits(b)]);

    [UnmanagedCallersOnly]
    private static void Uniform3F(int at, float a, float b, float c) => State(5, [(uint)at, Bits(a), Bits(b), Bits(c)]);

    [UnmanagedCallersOnly]
    private static void Uniform4F(int at, float a, float b, float c, float d) => State(6, [(uint)at, Bits(a), Bits(b), Bits(c), Bits(d)]);

    [UnmanagedCallersOnly]
    private static void UniformMatrix(int at, uint count, byte transpose, float* values)
    {
        if (s_hash is { } hash)
        {
            State(7, [(uint)at, count, transpose]);
            hash.AppendData(new ReadOnlySpan<byte>(values, checked((int)count * 64)));
        }
    }

    [UnmanagedCallersOnly]
    private static void Enable(uint cap) => State(8, [cap]);

    [UnmanagedCallersOnly]
    private static void Disable(uint cap) => State(9, [cap]);

    [UnmanagedCallersOnly]
    private static void BlendFunc(uint a, uint b) => State(10, [a, b]);

    [UnmanagedCallersOnly]
    private static void BlendFuncSeparate(uint a, uint b, uint c, uint d) => State(11, [a, b, c, d]);

    [UnmanagedCallersOnly]
    private static void BlendEquation(uint a) => State(12, [a]);

    [UnmanagedCallersOnly]
    private static void Viewport(int x, int y, uint w, uint h) => State(13, [(uint)x, (uint)y, w, h]);

    [UnmanagedCallersOnly]
    private static void Clear(uint mask) => State(14, [mask]);

    [UnmanagedCallersOnly]
    private static void ClearColor(float a, float b, float c, float d) => State(15, [Bits(a), Bits(b), Bits(c), Bits(d)]);

    [UnmanagedCallersOnly]
    private static void BindFramebuffer(uint target, uint name) => State(16, [target, name]);

    [UnmanagedCallersOnly]
    private static int Complete(int target)
    {
        _ = target;
        return 0x8CD5;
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
            "glDrawArrays" => (nint)(delegate* unmanaged<uint, int, uint, void>)&DrawArrays,
            "glUniform1i" => (nint)(delegate* unmanaged<int, int, void>)&Uniform1I,
            "glUniform1f" => (nint)(delegate* unmanaged<int, float, void>)&Uniform1F,
            "glUniform2f" => (nint)(delegate* unmanaged<int, float, float, void>)&Uniform2F,
            "glUniform3f" => (nint)(delegate* unmanaged<int, float, float, float, void>)&Uniform3F,
            "glUniform4f" => (nint)(delegate* unmanaged<int, float, float, float, float, void>)&Uniform4F,
            "glUniformMatrix4fv" => (nint)(delegate* unmanaged<int, uint, byte, float*, void>)&UniformMatrix,
            "glEnable" => (nint)(delegate* unmanaged<uint, void>)&Enable,
            "glDisable" => (nint)(delegate* unmanaged<uint, void>)&Disable,
            "glBlendFunc" => (nint)(delegate* unmanaged<uint, uint, void>)&BlendFunc,
            "glBlendFuncSeparate" => (nint)(delegate* unmanaged<uint, uint, uint, uint, void>)&BlendFuncSeparate,
            "glBlendEquation" => (nint)(delegate* unmanaged<uint, void>)&BlendEquation,
            "glViewport" => (nint)(delegate* unmanaged<int, int, uint, uint, void>)&Viewport,
            "glClear" => (nint)(delegate* unmanaged<uint, void>)&Clear,
            "glClearColor" => (nint)(delegate* unmanaged<float, float, float, float, void>)&ClearColor,
            "glBindFramebuffer" => (nint)(delegate* unmanaged<uint, uint, void>)&BindFramebuffer,
            "glCheckFramebufferStatus" => (nint)(delegate* unmanaged<int, int>)&Complete,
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
