// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Silk.NET.Core.Contexts;
using Silk.NET.OpenGL;

namespace Carbon.Graphics.OpenGL.Tests;

/// <summary>
/// A Silk <see cref="GL"/> with no driver behind it: buffer entry points record what they are asked to do, every
/// other entry point is a no-op. Lets buffer upload rules run in xUnit (audit round 2, PERF-11). Not thread-safe:
/// one instance at a time per test.
/// </summary>
internal static unsafe class RecordingGl
{
    /// <summary>One recorded <c>glBufferData</c> or <c>glBufferSubData</c> call.</summary>
    /// <param name="Name">Entry point name.</param>
    /// <param name="Target">Buffer target.</param>
    /// <param name="Offset">Byte offset (sub-data only).</param>
    /// <param name="Size">Byte size.</param>
    /// <param name="HasData">Whether a data pointer was passed (orphaning passes none).</param>
    internal readonly record struct BufferCall(string Name, uint Target, long Offset, long Size, bool HasData);

    /// <summary>One recorded GL state or program call.</summary>
    internal readonly record struct StateCall(string Name, uint Arg0, uint Arg1 = 0);

    /// <summary>One recorded <c>glUniform*</c> call: the program in use, the location and the values.</summary>
    internal readonly record struct UniformCall(string Name, uint Program, int Location, string Values);

    private static readonly StubContext s_context = new();

    [ThreadStatic]
    private static List<UniformCall>? s_uniformCalls;

    [ThreadStatic]
    private static List<string>? s_shaderSources;

    [ThreadStatic]
    private static uint s_program;

    [ThreadStatic]
    private static uint s_nextProgram;

    [ThreadStatic]
    private static List<BufferCall>? s_calls;

    [ThreadStatic]
    private static List<StateCall>? s_stateCalls;

    /// <summary>Gets the calls recorded on this thread since <see cref="Create"/>.</summary>
    public static List<BufferCall> Calls => s_calls ??= [];

    /// <summary>Gets the state/program calls recorded on this thread since <see cref="Create"/>.</summary>
    public static List<StateCall> StateCalls => s_stateCalls ??= [];

    /// <summary>Gets the uniform calls recorded on this thread since <see cref="Create"/>.</summary>
    public static List<UniformCall> UniformCalls => s_uniformCalls ??= [];

    /// <summary>Creates a recording GL and clears the recorded calls.</summary>
    /// <returns>The GL.</returns>
    public static List<string> ShaderSources => s_shaderSources ??= [];

    public static GL Create()
    {
        Calls.Clear();
        StateCalls.Clear();
        UniformCalls.Clear();
        ShaderSources.Clear();
        s_program = 0;
        s_nextProgram = 0;
        return new GL(s_context);
    }

    [UnmanagedCallersOnly]
    private static void BufferData(uint target, nint size, void* data, uint usage)
    {
        _ = usage;
        Calls.Add(new BufferCall("glBufferData", target, 0, size, data is not null));
    }

    [UnmanagedCallersOnly]
    private static void BufferSubData(uint target, nint offset, nint size, void* data) =>
        Calls.Add(new BufferCall("glBufferSubData", target, offset, size, data is not null));

    [UnmanagedCallersOnly]
    private static void GenBuffers(int count, uint* buffers)
    {
        for (int i = 0; i < count; i++)
        {
            buffers[i] = (uint)(i + 1);
        }
    }

    [UnmanagedCallersOnly]
    private static void TexParameteri(uint target, uint name, int value)
    {
        _ = target;
        StateCalls.Add(new StateCall("glTexParameteri", name, (uint)value));
    }

    [UnmanagedCallersOnly]
    private static void BlendFuncSeparate(uint srcRgb, uint dstRgb, uint srcAlpha, uint dstAlpha)
    {
        _ = dstRgb;
        _ = srcAlpha;
        _ = dstAlpha;
        StateCalls.Add(new StateCall("glBlendFuncSeparate", srcRgb));
    }

    [UnmanagedCallersOnly]
    private static void UseProgram(uint program)
    {
        s_program = program;
        StateCalls.Add(new StateCall("glUseProgram", program));
    }

    [UnmanagedCallersOnly]
    private static void Uniform1i(int location, int x) => Record("glUniform1i", location, FormattableString.Invariant($"{x}"));

    [UnmanagedCallersOnly]
    private static void Uniform1f(int location, float x) => Record("glUniform1f", location, FormattableString.Invariant($"{x}"));

    [UnmanagedCallersOnly]
    private static void Uniform2f(int location, float x, float y) => Record("glUniform2f", location, FormattableString.Invariant($"{x} {y}"));

    [UnmanagedCallersOnly]
    private static void Uniform3f(int location, float x, float y, float z) =>
        Record("glUniform3f", location, FormattableString.Invariant($"{x} {y} {z}"));

    // The first component names the matrix in a test.
    [UnmanagedCallersOnly]
    private static void UniformMatrix4(int location, uint count, byte transpose, float* value)
    {
        _ = (count, transpose);
        Record("glUniformMatrix4fv", location, FormattableString.Invariant($"{value[0]}"));
    }

    private static void Record(string name, int location, string values) =>
        UniformCalls.Add(new UniformCall(name, s_program, location, values));

    [UnmanagedCallersOnly]
    private static void ShaderSource(uint shader, uint count, byte** strings, int* lengths)
    {
        _ = (shader, count);
        ShaderSources.Add(Marshal.PtrToStringUTF8((nint)strings[0], lengths is null ? new ReadOnlySpan<byte>(strings[0], int.MaxValue).IndexOf((byte)0) : lengths[0]));
    }

    // Shader and program names: zero would read as a failed creation, and two programs have two names.
    [UnmanagedCallersOnly]
    private static uint Named() => ++s_nextProgram;

    [UnmanagedCallersOnly]
    private static void Succeed(uint handle, uint parameter, int* result)
    {
        _ = (handle, parameter);
        *result = 1;
    }

    [UnmanagedCallersOnly]
    private static nint Noop() => 0;

    private sealed class StubContext : INativeContext
    {
        public nint GetProcAddress(string proc, int? slot = null) => proc switch
        {
            "glBufferData" => (nint)(delegate* unmanaged<uint, nint, void*, uint, void>)&BufferData,
            "glBufferSubData" => (nint)(delegate* unmanaged<uint, nint, nint, void*, void>)&BufferSubData,
            "glGenBuffers" => (nint)(delegate* unmanaged<int, uint*, void>)&GenBuffers,
            "glTexParameteri" => (nint)(delegate* unmanaged<uint, uint, int, void>)&TexParameteri,
            "glBlendFuncSeparate" => (nint)(delegate* unmanaged<uint, uint, uint, uint, void>)&BlendFuncSeparate,
            "glShaderSource" => (nint)(delegate* unmanaged<uint, uint, byte**, int*, void>)&ShaderSource,
            "glUseProgram" => (nint)(delegate* unmanaged<uint, void>)&UseProgram,
            "glUniform1i" => (nint)(delegate* unmanaged<int, int, void>)&Uniform1i,
            "glUniform1f" => (nint)(delegate* unmanaged<int, float, void>)&Uniform1f,
            "glUniform2f" => (nint)(delegate* unmanaged<int, float, float, void>)&Uniform2f,
            "glUniform3f" => (nint)(delegate* unmanaged<int, float, float, float, void>)&Uniform3f,
            "glUniformMatrix4fv" => (nint)(delegate* unmanaged<int, uint, byte, float*, void>)&UniformMatrix4,
            "glCreateShader" or "glCreateProgram" => (nint)(delegate* unmanaged<uint>)&Named,
            "glGetShaderiv" or "glGetProgramiv" => (nint)(delegate* unmanaged<uint, uint, int*, void>)&Succeed,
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
