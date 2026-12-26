// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Carbon.Graphics.OpenGL.Shaders;

/// <summary>
/// The value each uniform location of one program was last sent. GL keeps a uniform with its program, so a value equal
/// to that one need not be sent again. A location costs an allocation on its first value only, and nothing is boxed.
/// </summary>
internal sealed class UniformMemory
{
    private readonly Dictionary<int, int> _integers = [];
    private readonly Dictionary<int, float> _scalars = [];
    private readonly Dictionary<int, Vector2> _pairs = [];
    private readonly Dictionary<int, Vector3> _triples = [];
    private readonly Dictionary<int, Matrix4x4> _matrices = [];

    public bool Learn(int location, int value) => Learn(_integers, location, in value);

    public bool Learn(int location, float value) => Learn(_scalars, location, in value);

    public bool Learn(int location, in Vector2 value) => Learn(_pairs, location, in value);

    public bool Learn(int location, in Vector3 value) => Learn(_triples, location, in value);

    public bool Learn(int location, in Matrix4x4 value) => Learn(_matrices, location, in value);

    // True when the location holds something else than the value, which is then what it holds.
    private static bool Learn<T>(Dictionary<int, T> told, int location, in T value)
        where T : struct, IEquatable<T>
    {
        // One look-up for the comparison and the store: this stands on the path of every uniform of every frame.
        ref T last = ref CollectionsMarshal.GetValueRefOrAddDefault(told, location, out bool known);
        if (known && last.Equals(value))
        {
            return false;
        }

        last = value;
        return true;
    }
}
