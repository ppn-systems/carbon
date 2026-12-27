// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Graphics.OpenGL.Buffers;
using Silk.NET.OpenGL;

namespace Carbon.Graphics.Batching.Procedural;

/// <summary>A vertex of a chunk mesh: where it lies, what the chunk's shader makes of it, and its colour.</summary>
/// <param name="Position">The position in world units.</param>
/// <param name="Mark">
/// Not a coordinate. Below 0 it names a kind of ground, whose brightness the shader steps (-1 land, -2 open water); 0 is
/// drawn as baked; above 0 it is how far the vertex bends in the wind, and from <see cref="HangMark"/> on how far down
/// something that hangs it lies. A mark moved by whole
/// <see cref="BandStride"/>s keeps that meaning and also names a band the shader may treat differently.
/// </param>
/// <param name="Color">The packed 32-bit colour (RGBA in little-endian order).</param>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct GroundVertex(Vector2 Position, float Mark, uint Color)
{
    /// <summary>The distance between two bands of <see cref="Mark"/>; every unbanded mark lies from -2 to 5.5.</summary>
    public const float BandStride = 8f;

    /// <summary>
    /// The mark of the line something hangs from: a mark of <see cref="HangMark"/> plus d, 0 &lt; d ≤ 1, is a vertex the
    /// share d of the way down to the hem, which the wind pushes by that share.
    /// </summary>
    public const float HangMark = 2f;

    /// <summary>Gets the band <see cref="Mark"/> lies in, 0 for one that was never moved.</summary>
    public int Band => (int)MathF.Floor((this.Mark + 2.5f) / BandStride);

    /// <summary>Gets <see cref="Mark"/> without its band: the kind of ground, or how far it bends.</summary>
    public float Kind => this.Mark - (this.Band * BandStride);

    /// <summary>Gets the vertex layout: position, colour and mark at the locations 0, 1 and 2.</summary>
    public static VertexLayout Layout { get; } = new(
        (uint)sizeof(GroundVertex),
        [
            new VertexElement(0, 2, VertexAttribPointerType.Float, false, 0),
            new VertexElement(1, 4, VertexAttribPointerType.UnsignedByte, true, 12),
            new VertexElement(2, 1, VertexAttribPointerType.Float, false, 8)
        ]);
}
