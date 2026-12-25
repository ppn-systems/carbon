// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Graphics.OpenGL.Buffers;
using Silk.NET.OpenGL;

namespace Carbon.Graphics.Batching.Procedural;

/// <summary>A vertex of a chunk mesh: where it lies, what the chunk's shader makes of it, and its colour.</summary>
/// <param name="Position">The position in world units.</param>
/// <param name="Mark">
/// Not a coordinate. Below 0 it names a kind of ground, whose brightness the shader steps (-1 land, -2 open water); 0 is
/// drawn as baked; above 0 it is how far the vertex bends in the wind.
/// </param>
/// <param name="Color">The packed 32-bit colour (RGBA in little-endian order).</param>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct GroundVertex(Vector2 Position, float Mark, uint Color)
{
    /// <summary>Gets the vertex layout: position, colour and mark at the locations 0, 1 and 2.</summary>
    public static VertexLayout Layout { get; } = new(
        (uint)sizeof(GroundVertex),
        [
            new VertexElement(0, 2, VertexAttribPointerType.Float, false, 0),
            new VertexElement(1, 4, VertexAttribPointerType.UnsignedByte, true, 12),
            new VertexElement(2, 1, VertexAttribPointerType.Float, false, 8)
        ]);
}
