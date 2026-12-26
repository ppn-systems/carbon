// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Silk.NET.Core.Contexts;
using Silk.NET.OpenGL;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// A Silk <see cref="GL"/> with no driver behind it that writes down, one line each, what a render pass asks of the
/// pipeline: programs, uniforms by name with their values, targets with their sizes, viewports, clears, draws and blits.
/// One instance per test.
/// </summary>
internal sealed unsafe class PassGl : INativeContext
{
    [ThreadStatic]
    private static PassGl? s_current;

    private readonly StringBuilder _log = new();
    private readonly List<string> _uniforms = [];
    private uint _nextName = 1;

    private PassGl()
    {
    }

    public static (PassGl Pass, GL Gl) Create()
    {
        PassGl pass = new();
        s_current = pass;
        return (pass, new GL(pass));
    }

    /// <summary>Writes a line of the test's own between the calls.</summary>
    public void Note(string text) => _ = _log.Append("# ").Append(text).Append('\n');

    /// <summary>Gets every line since <see cref="Create"/>.</summary>
    public override string ToString() => _log.ToString();

    public nint GetProcAddress(string proc, int? slot = null) => proc switch
    {
        "glGenTextures" or "glGenFramebuffers" or "glGenVertexArrays" => (nint)(delegate* unmanaged<int, uint*, void>)&Generate,
        "glCreateShader" or "glCreateProgram" => (nint)(delegate* unmanaged<nint>)&Named,
        "glGetShaderiv" or "glGetProgramiv" => (nint)(delegate* unmanaged<uint, uint, int*, void>)&Succeed,
        "glCheckFramebufferStatus" => (nint)(delegate* unmanaged<uint, uint>)&Complete,
        "glGetUniformLocation" => (nint)(delegate* unmanaged<uint, byte*, int>)&Locate,
        "glUseProgram" => (nint)(delegate* unmanaged<uint, void>)&UseProgram,
        "glUniform1i" => (nint)(delegate* unmanaged<int, int, void>)&Uniform1i,
        "glUniform1f" => (nint)(delegate* unmanaged<int, float, void>)&Uniform1f,
        "glUniform2f" => (nint)(delegate* unmanaged<int, float, float, void>)&Uniform2f,
        "glUniform3f" => (nint)(delegate* unmanaged<int, float, float, float, void>)&Uniform3f,
        "glBindFramebuffer" => (nint)(delegate* unmanaged<uint, uint, void>)&BindFramebuffer,
        "glViewport" => (nint)(delegate* unmanaged<int, int, uint, uint, void>)&Viewport,
        "glClearColor" => (nint)(delegate* unmanaged<float, float, float, float, void>)&ClearColor,
        "glClear" => (nint)(delegate* unmanaged<uint, void>)&Clear,
        "glTexImage2D" => (nint)(delegate* unmanaged<uint, int, int, uint, uint, int, uint, uint, void*, void>)&TexImage,
        "glTexParameteri" => (nint)(delegate* unmanaged<uint, uint, int, void>)&TexParameter,
        "glActiveTexture" => (nint)(delegate* unmanaged<uint, void>)&ActiveTexture,
        "glBindTexture" => (nint)(delegate* unmanaged<uint, uint, void>)&BindTexture,
        "glBindVertexArray" => (nint)(delegate* unmanaged<uint, void>)&BindVertexArray,
        "glEnable" => (nint)(delegate* unmanaged<uint, void>)&Enable,
        "glDisable" => (nint)(delegate* unmanaged<uint, void>)&Disable,
        "glDrawArrays" => (nint)(delegate* unmanaged<uint, int, uint, void>)&DrawArrays,
        "glBlitFramebuffer" => (nint)(delegate* unmanaged<int, int, int, int, int, int, int, int, uint, uint, void>)&Blit,
        "glDeleteTextures" => (nint)(delegate* unmanaged<int, uint*, void>)&DeleteTextures,
        "glDeleteFramebuffers" => (nint)(delegate* unmanaged<int, uint*, void>)&DeleteFramebuffers,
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

    private static void Write(string name, params ReadOnlySpan<double> values)
    {
        StringBuilder log = s_current!._log;
        _ = log.Append(name);
        foreach (double value in values)
        {
            _ = log.Append(' ').Append(value.ToString("G7", CultureInfo.InvariantCulture));
        }

        _ = log.Append('\n');
    }

    private static string UniformName(int location) => s_current!._uniforms[location];

    [UnmanagedCallersOnly]
    private static void Generate(int count, uint* names)
    {
        for (int i = 0; i < count; i++)
        {
            names[i] = s_current!._nextName++;
        }
    }

    // Shader and program names: zero would read as a failed creation.
    [UnmanagedCallersOnly]
    private static nint Named() => 1;

    [UnmanagedCallersOnly]
    private static void Succeed(uint handle, uint parameter, int* result)
    {
        _ = handle;
        _ = parameter;
        *result = 1;
    }

    // GL_FRAMEBUFFER_COMPLETE, so an off-screen target can be created.
    [UnmanagedCallersOnly]
    private static uint Complete(uint target)
    {
        _ = target;
        return 0x8CD5;
    }

    [UnmanagedCallersOnly]
    private static int Locate(uint program, byte* name)
    {
        _ = program;
        s_current!._uniforms.Add(Marshal.PtrToStringUTF8((nint)name)!);
        return s_current._uniforms.Count - 1;
    }

    [UnmanagedCallersOnly]
    private static void UseProgram(uint program) => Write("use", program);

    [UnmanagedCallersOnly]
    private static void Uniform1i(int location, int x) => Write("uniform1i " + UniformName(location), x);

    [UnmanagedCallersOnly]
    private static void Uniform1f(int location, float x) => Write("uniform1f " + UniformName(location), x);

    [UnmanagedCallersOnly]
    private static void Uniform2f(int location, float x, float y) => Write("uniform2f " + UniformName(location), x, y);

    [UnmanagedCallersOnly]
    private static void Uniform3f(int location, float x, float y, float z) => Write("uniform3f " + UniformName(location), x, y, z);

    [UnmanagedCallersOnly]
    private static void BindFramebuffer(uint target, uint framebuffer) => Write("bindFramebuffer", target, framebuffer);

    [UnmanagedCallersOnly]
    private static void Viewport(int x, int y, uint width, uint height) => Write("viewport", x, y, width, height);

    [UnmanagedCallersOnly]
    private static void ClearColor(float r, float g, float b, float a) => Write("clearColor", r, g, b, a);

    [UnmanagedCallersOnly]
    private static void Clear(uint mask) => Write("clear", mask);

    [UnmanagedCallersOnly]
    private static void TexImage(uint target, int level, int internalFormat, uint width, uint height, int border, uint format, uint type, void* pixels)
    {
        _ = (target, level, internalFormat, border, format, type);
        Write("texImage", width, height);
    }

    [UnmanagedCallersOnly]
    private static void TexParameter(uint target, uint name, int value)
    {
        _ = target;
        Write("texParameter", name, value);
    }

    [UnmanagedCallersOnly]
    private static void ActiveTexture(uint unit) => Write("activeTexture", unit);

    [UnmanagedCallersOnly]
    private static void BindTexture(uint target, uint texture)
    {
        _ = target;
        Write("bindTexture", texture);
    }

    [UnmanagedCallersOnly]
    private static void BindVertexArray(uint array) => Write("bindVertexArray", array);

    [UnmanagedCallersOnly]
    private static void Enable(uint capability) => Write("enable", capability);

    [UnmanagedCallersOnly]
    private static void Disable(uint capability) => Write("disable", capability);

    [UnmanagedCallersOnly]
    private static void DrawArrays(uint mode, int first, uint count) => Write("drawArrays", mode, first, count);

    [UnmanagedCallersOnly]
    private static void Blit(int sx0, int sy0, int sx1, int sy1, int dx0, int dy0, int dx1, int dy1, uint mask, uint filter) =>
        Write("blit", sx0, sy0, sx1, sy1, dx0, dy0, dx1, dy1, mask, filter);

    [UnmanagedCallersOnly]
    private static void DeleteTextures(int count, uint* names) => Write("deleteTexture", names[count - 1]);

    [UnmanagedCallersOnly]
    private static void DeleteFramebuffers(int count, uint* names) => Write("deleteFramebuffer", names[count - 1]);

    [UnmanagedCallersOnly]
    private static nint Noop() => 0;
}
