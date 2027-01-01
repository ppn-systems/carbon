// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.States;
using Silk.NET.OpenGL;

namespace Carbon.Graphics.OpenGL.Shaders;

/// <summary>
/// Encapsulates an OpenGL shader program composed of vertex and fragment stages with high-speed uniform caching.
/// The program remembers what each uniform was last sent, so a caller sets what it wants and pays only for a change.
/// </summary>
public sealed class Shader : IDisposable
{
    private readonly GL _gl;
    private readonly GlStateCache _stateCache;
    private readonly string _header;
    private readonly ShaderUniformCache _uniformCache;
    private readonly UniformMemory _memory = new();
    private bool _disposed;

    /// <summary>Gets the program handle.</summary>
    public uint Handle { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="Shader"/> class, compiling and linking vertex and fragment sources.
    /// </summary>
    /// <param name="device">The graphics device, whose profile gives each source its header.</param>
    /// <param name="vertexSource">The GLSL source code for the vertex shader, without a version.</param>
    /// <param name="fragmentSource">The GLSL source code for the fragment shader, without a version.</param>
    public Shader(IGraphicsDevice device, string vertexSource, string fragmentSource)
    {
        ArgumentNullException.ThrowIfNull(device);
        _gl = device.Gl;
        _stateCache = device.StateCache;
        _header = GraphicsProfileRules.ShaderHeader(device.Profile);
        ArgumentException.ThrowIfNullOrWhiteSpace(vertexSource, nameof(vertexSource));
        ArgumentException.ThrowIfNullOrWhiteSpace(fragmentSource, nameof(fragmentSource));

        uint vertexShader = this.CompileShaderStage(ShaderType.VertexShader, vertexSource);
        uint fragmentShader = 0;
        uint program = 0;

        try
        {
            fragmentShader = this.CompileShaderStage(ShaderType.FragmentShader, fragmentSource);

            program = _gl.CreateProgram();
            if (program == 0)
            {
                throw new InvalidOperationException("Failed to create OpenGL shader program.");
            }

            _gl.AttachShader(program, vertexShader);
            _gl.AttachShader(program, fragmentShader);
            _gl.LinkProgram(program);

            _gl.GetProgram(program, ProgramPropertyARB.LinkStatus, out int linkStatus);
            if (linkStatus == 0)
            {
                string infoLog = _gl.GetProgramInfoLog(program);
                throw new InvalidOperationException($"Shader program linking failed: {infoLog}");
            }

            _gl.DetachShader(program, vertexShader);
            _gl.DetachShader(program, fragmentShader);
            _gl.DeleteShader(vertexShader);
            _gl.DeleteShader(fragmentShader);
            vertexShader = 0;
            fragmentShader = 0;

            this.Handle = program;
            _uniformCache = new ShaderUniformCache(_gl, this.Handle);
        }
        catch
        {
            if (vertexShader != 0)
            {
                _gl.DeleteShader(vertexShader);
            }

            if (fragmentShader != 0)
            {
                _gl.DeleteShader(fragmentShader);
            }

            if (program != 0)
            {
                _stateCache.InvalidateProgram(program);
                _gl.DeleteProgram(program);
            }

            throw;
        }
    }

    /// <summary>Binds this shader program to the pipeline.</summary>
    public void Bind()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _stateCache.UseProgram(this.Handle);
    }

    /// <summary>Gets the location of a uniform, asking the driver on first access only.</summary>
    /// <param name="name">The uniform name declared in GLSL source.</param>
    /// <returns>The location, or -1 if the uniform does not exist.</returns>
    public int GetUniformLocation(string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _uniformCache.GetLocation(name);
    }

    /// <summary>Sends an integer to a uniform unless it was the last value sent there; does nothing at location -1.</summary>
    /// <param name="location">The uniform location.</param>
    /// <param name="value">The value.</param>
    public void SetUniform(int location, int value)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (location != -1 && _memory.Learn(location, value))
        {
            this.Bind();
            _gl.Uniform1(location, value);
        }
    }

    /// <summary>Sends a float to a uniform unless it was the last value sent there; does nothing at location -1.</summary>
    /// <param name="location">The uniform location.</param>
    /// <param name="value">The value.</param>
    public void SetUniform(int location, float value)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (location != -1 && _memory.Learn(location, value))
        {
            this.Bind();
            _gl.Uniform1(location, value);
        }
    }

    /// <summary>Sends a two-part vector to a uniform unless it was the last value sent there; does nothing at location -1.</summary>
    /// <param name="location">The uniform location.</param>
    /// <param name="value">The value.</param>
    public void SetUniform(int location, in Vector2 value)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (location != -1 && _memory.Learn(location, value))
        {
            this.Bind();
            _gl.Uniform2(location, value.X, value.Y);
        }
    }

    /// <summary>Sends a three-part vector to a uniform unless it was the last value sent there; does nothing at location -1.</summary>
    /// <param name="location">The uniform location.</param>
    /// <param name="value">The value.</param>
    public void SetUniform(int location, in Vector3 value)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (location != -1 && _memory.Learn(location, value))
        {
            this.Bind();
            _gl.Uniform3(location, value.X, value.Y, value.Z);
        }
    }

    /// <summary>Sends a 4x4 matrix to a uniform unless it was the last value sent there; does nothing at location -1.</summary>
    /// <param name="location">The uniform location.</param>
    /// <param name="value">The value.</param>
    public unsafe void SetUniform(int location, in Matrix4x4 value)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (location != -1 && _memory.Learn(location, value))
        {
            this.Bind();
            fixed (Matrix4x4* ptr = &value)
            {
                _gl.UniformMatrix4(location, 1, false, (float*)ptr);
            }
        }
    }

    private uint CompileShaderStage(ShaderType type, string source)
    {
        uint shader = _gl.CreateShader(type);
        if (shader == 0)
        {
            throw new InvalidOperationException($"Failed to allocate OpenGL shader of type {type}.");
        }

        _gl.ShaderSource(shader, string.Concat(_header, source));
        _gl.CompileShader(shader);

        _gl.GetShader(shader, ShaderParameterName.CompileStatus, out int status);
        if (status == 0)
        {
            string log = _gl.GetShaderInfoLog(shader);
            _gl.DeleteShader(shader);
            throw new InvalidOperationException($"Compilation error in {type}: {log}");
        }

        return shader;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            _stateCache.InvalidateProgram(this.Handle);
            _gl.DeleteProgram(this.Handle);
            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }
}
