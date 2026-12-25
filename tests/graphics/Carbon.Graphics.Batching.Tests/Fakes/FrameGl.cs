// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Silk.NET.Core.Contexts;
using Silk.NET.OpenGL;

namespace Carbon.Graphics.Batching.Tests.Fakes;

/// <summary>
/// A Silk <see cref="GL"/> with no driver behind it that keeps what a draw call would read: the buffer contents, the
/// attribute pointers of each vertex array and its index buffer. So a test sees the triangles the GPU would get,
/// whatever the batches store them in. One instance per test.
/// </summary>
internal sealed unsafe class FrameGl : INativeContext
{
    private const uint ArrayBuffer = 0x8892;
    private const uint ElementArrayBuffer = 0x8893;
    private const uint UnsignedShort = 0x1403;

    [ThreadStatic]
    private static FrameGl? s_current;

    private readonly Dictionary<uint, byte[]> _buffers = [];
    private readonly Dictionary<(uint Array, uint Location), Attribute> _attributes = [];
    private readonly Dictionary<uint, uint> _indexBuffers = [];
    private uint _nextName = 1;
    private uint _array;
    private uint _arrayBuffer;

    private FrameGl()
    {
    }

    /// <summary>The recorded draw calls, one entry each.</summary>
    public List<Draw> Draws { get; } = [];

    /// <summary>The texture the next draw call reads, as <see cref="FakeTexture.Bind"/> sets it.</summary>
    public uint BoundTexture { get; set; }

    public static (FrameGl Frame, GL Gl) Create()
    {
        FrameGl frame = new();
        s_current = frame;
        return (frame, new GL(frame));
    }

    /// <summary>Every draw call as text: a header and one line per index, each with the vertex it names.</summary>
    public string Describe()
    {
        StringBuilder text = new();
        foreach (Draw draw in this.Draws)
        {
            _ = text.Append("draw texture=").Append(draw.Texture).Append(" indices=").Append(draw.Vertices.Count).Append('\n');
            foreach (Vertex vertex in draw.Vertices)
            {
                _ = text.Append(Number(vertex.X)).Append(' ').Append(Number(vertex.Y)).Append(' ')
                    .Append(vertex.Color.ToString("x8", CultureInfo.InvariantCulture));
                if (vertex.TexCoord is { } uv)
                {
                    _ = text.Append(' ').Append(Number(uv.U)).Append(' ').Append(Number(uv.V));
                }

                _ = text.Append('\n');
            }
        }

        return text.ToString();
    }

    public nint GetProcAddress(string proc, int? slot = null) => proc switch
    {
        "glGenBuffers" or "glGenVertexArrays" => (nint)(delegate* unmanaged<int, uint*, void>)&Generate,
        "glBindBuffer" => (nint)(delegate* unmanaged<uint, uint, void>)&BindBuffer,
        "glBindVertexArray" => (nint)(delegate* unmanaged<uint, void>)&BindVertexArray,
        "glBufferData" => (nint)(delegate* unmanaged<uint, nint, void*, uint, void>)&BufferData,
        "glBufferSubData" => (nint)(delegate* unmanaged<uint, nint, nint, void*, void>)&BufferSubData,
        "glVertexAttribPointer" => (nint)(delegate* unmanaged<uint, int, uint, byte, uint, nint, void>)&AttributePointer,
        "glDrawElements" => (nint)(delegate* unmanaged<uint, uint, uint, nint, void>)&DrawElements,
        "glGetShaderiv" or "glGetProgramiv" => (nint)(delegate* unmanaged<uint, uint, int*, void>)&Succeed,
        "glCreateShader" or "glCreateProgram" => (nint)(delegate* unmanaged<nint>)&Named,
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

    private static string Number(float value) => (MathF.Round(value, 3) + 0f).ToString("0.###", CultureInfo.InvariantCulture);

    [UnmanagedCallersOnly]
    private static void Generate(int count, uint* names)
    {
        for (int i = 0; i < count; i++)
        {
            names[i] = s_current!._nextName++;
        }
    }

    [UnmanagedCallersOnly]
    private static void BindBuffer(uint target, uint buffer)
    {
        if (target == ArrayBuffer)
        {
            s_current!._arrayBuffer = buffer;
        }
        else if (target == ElementArrayBuffer)
        {
            s_current!._indexBuffers[s_current._array] = buffer;
        }
    }

    [UnmanagedCallersOnly]
    private static void BindVertexArray(uint array) => s_current!._array = array;

    [UnmanagedCallersOnly]
    private static void BufferData(uint target, nint size, void* data, uint usage)
    {
        _ = usage;
        byte[] store = new byte[size];
        if (data is not null)
        {
            new ReadOnlySpan<byte>(data, (int)size).CopyTo(store);
        }

        s_current!._buffers[s_current.Bound(target)] = store;
    }

    [UnmanagedCallersOnly]
    private static void BufferSubData(uint target, nint offset, nint size, void* data) =>
        new ReadOnlySpan<byte>(data, (int)size).CopyTo(s_current!._buffers[s_current.Bound(target)].AsSpan((int)offset));

    [UnmanagedCallersOnly]
    private static void AttributePointer(uint location, int components, uint type, byte normalized, uint stride, nint offset)
    {
        _ = type;
        _ = normalized;
        s_current!._attributes[(s_current._array, location)] = new Attribute(s_current._arrayBuffer, components, (int)stride, (int)offset);
    }

    [UnmanagedCallersOnly]
    private static void DrawElements(uint mode, uint count, uint type, nint offset)
    {
        _ = mode;
        FrameGl frame = s_current!;
        byte[] indices = frame._buffers[frame._indexBuffers[frame._array]];
        List<Vertex> vertices = new((int)count);
        for (int i = 0; i < count; i++)
        {
            int index = type == UnsignedShort
                ? BitConverter.ToUInt16(indices, (int)offset + (i * 2))
                : (int)BitConverter.ToUInt32(indices, (int)offset + (i * 4));
            vertices.Add(frame.VertexAt(index));
        }

        frame.Draws.Add(new Draw(frame.BoundTexture, vertices));
    }

    [UnmanagedCallersOnly]
    private static void Succeed(uint handle, uint parameter, int* result)
    {
        _ = handle;
        _ = parameter;
        *result = 1;
    }

    // Shader and program names: zero would read as a failed creation.
    [UnmanagedCallersOnly]
    private static nint Named() => 1;

    [UnmanagedCallersOnly]
    private static nint Noop() => 0;

    private uint Bound(uint target) => target == ArrayBuffer ? _arrayBuffer : _indexBuffers[_array];

    private Vertex VertexAt(int index)
    {
        Attribute position = _attributes[(_array, 0)];
        Attribute color = _attributes[(_array, 1)];
        byte[] store = _buffers[position.Buffer];
        int at = (index * position.Stride) + position.Offset;
        (float, float)? texCoord = null;
        if (_attributes.TryGetValue((_array, 2), out Attribute uv))
        {
            int from = (index * uv.Stride) + uv.Offset;
            texCoord = (BitConverter.ToSingle(store, from), BitConverter.ToSingle(store, from + 4));
        }

        return new Vertex(
            BitConverter.ToSingle(store, at),
            BitConverter.ToSingle(store, at + 4),
            BitConverter.ToUInt32(store, (index * color.Stride) + color.Offset),
            texCoord);
    }

    internal readonly record struct Vertex(float X, float Y, uint Color, (float U, float V)? TexCoord);

    internal sealed record Draw(uint Texture, IReadOnlyList<Vertex> Vertices);

    private readonly record struct Attribute(uint Buffer, int Components, int Stride, int Offset);
}
