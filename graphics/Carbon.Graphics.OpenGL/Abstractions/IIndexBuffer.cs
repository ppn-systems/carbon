// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.OpenGL.Abstractions;

/// <summary>
/// Defines the contract for an OpenGL index buffer (EBO).
/// </summary>
public interface IIndexBuffer : IDisposable
{
    /// <summary>
    /// Gets the OpenGL buffer handle.
    /// </summary>
    uint Handle { get; }
}
