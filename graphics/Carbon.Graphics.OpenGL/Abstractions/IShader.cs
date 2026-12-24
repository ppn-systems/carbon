// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Graphics.OpenGL.Abstractions;

/// <summary>
/// Defines the contract for an OpenGL shader program and its uniform bindings.
/// </summary>
public interface IShader : IDisposable
{
    /// <summary>
    /// Binds this shader program to the GPU pipeline.
    /// </summary>
    void Bind();

    /// <summary>
    /// Queries the cached integer uniform location index for high-speed repeated access.
    /// </summary>
    /// <param name="name">The uniform name declared in GLSL source.</param>
    /// <returns>The uniform location index, or -1 if the uniform does not exist.</returns>
    int GetUniformLocation(string name);

    /// <summary>
    /// Sets an integer uniform value directly by cached location index (zero string hashing).
    /// </summary>
    /// <param name="location">The cached uniform location index.</param>
    /// <param name="value">The integer value.</param>
    void SetUniform(int location, int value);

    /// <summary>
    /// Sets a 4x4 matrix uniform value directly by cached location index (zero string hashing).
    /// </summary>
    /// <param name="location">The cached uniform location index.</param>
    /// <param name="value">The 4x4 matrix.</param>
    void SetUniform(int location, in Matrix4x4 value);
}
