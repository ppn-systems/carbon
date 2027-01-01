// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;
using Shader = Carbon.Graphics.OpenGL.Shaders.Shader;

namespace Carbon.Graphics.OpenGL.Tests;

/// <summary>A program remembers what it was last told: a uniform is sent again only when its value changes.</summary>
public sealed class ShaderUniformTests
{
    private static readonly int[] s_firstSameOtherAndBack = [0, 0, 1, 1, 0];

    public static TheoryData<string> Kinds => new("int", "float", "vector2", "vector3", "matrix");

    [Theory]
    [MemberData(nameof(Kinds))]
    public void SetUniform_FirstSameOtherAndBack_SendsEachChangeOnce(string kind)
    {
        using GL gl = RecordingGl.Create();
        using GraphicsDevice device = new(gl);
        using Shader shader = Create(device);

        foreach (int value in s_firstSameOtherAndBack)
        {
            Send(shader, kind, 4, value);
        }

        RecordingGl.UniformCalls.Select(call => call.Values.Split(' ')[0]).Should().Equal(
            ["0", "1", "0"], "the first value is sent, a zero too, and after it only a change");
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void SetUniform_TwoLocations_AreRememberedApart(string kind)
    {
        using GL gl = RecordingGl.Create();
        using GraphicsDevice device = new(gl);
        using Shader shader = Create(device);

        Send(shader, kind, 4, 1);
        Send(shader, kind, 5, 1);
        Send(shader, kind, 4, 1);
        Send(shader, kind, 5, 1);

        RecordingGl.UniformCalls.Select(call => call.Location).Should().Equal(4, 5);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void SetUniform_TwoPrograms_EachIsToldItsOwn(string kind)
    {
        using GL gl = RecordingGl.Create();
        using GraphicsDevice device = new(gl);
        using Shader first = Create(device);
        using Shader second = Create(device);

        Send(first, kind, 4, 1);
        Send(second, kind, 4, 1);
        Send(first, kind, 4, 1);
        Send(second, kind, 4, 1);

        RecordingGl.UniformCalls.Select(call => call.Program).Should().Equal(first.Handle, second.Handle);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void SetUniform_NoSuchLocation_SendsNothing(string kind)
    {
        using GL gl = RecordingGl.Create();
        using GraphicsDevice device = new(gl);
        using Shader shader = Create(device);

        Send(shader, kind, -1, 1);

        RecordingGl.UniformCalls.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void SetUniform_AfterTheFirstValue_AllocatesNothing(string kind)
    {
        // A GL that records nothing, so that only the shader is measured.
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using Shader shader = Create(device);

        AllocationResult result = AllocationProbe.Measure(1000, 1000, i => Send(shader, kind, 4, i % 2));

        result.Bytes.Should().Be(0, result.ToString());
    }

    private static Shader Create(GraphicsDevice device) => new(device, "vertex", "fragment");

    private static void Send(Shader shader, string kind, int location, int value)
    {
        switch (kind)
        {
            case "int":
                shader.SetUniform(location, value);
                break;
            case "float":
                shader.SetUniform(location, (float)value);
                break;
            case "vector2":
                shader.SetUniform(location, new Vector2(value, 2f));
                break;
            case "vector3":
                shader.SetUniform(location, new Vector3(value, 2f, 3f));
                break;
            default:
                shader.SetUniform(location, Matrix4x4.CreateScale(value));
                break;
        }
    }
}
