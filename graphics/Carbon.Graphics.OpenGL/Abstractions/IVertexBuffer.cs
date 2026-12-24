// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.OpenGL.Abstractions;

/// <summary>
/// Defines the non-generic contract for binding a vertex buffer.
/// </summary>
public interface IVertexBuffer : IDisposable
{
    /// <summary>
    /// Gets the OpenGL buffer handle.
    /// </summary>
    uint Handle { get; }
}
