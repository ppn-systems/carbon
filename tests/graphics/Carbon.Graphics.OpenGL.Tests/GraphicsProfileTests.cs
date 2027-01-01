// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;
using Shader = Carbon.Graphics.OpenGL.Shaders.Shader;

namespace Carbon.Graphics.OpenGL.Tests;

/// <summary>One source compiles in both profiles: the device's profile puts the header before it (ADR-221 D6).</summary>
public sealed class GraphicsProfileTests
{
    private const string Vertex = "void main() { }";
    private const string Fragment = "// what the next lines do\nvoid main() { }";

    [Fact]
    public void Shader_OnCore_SendsTheCoreVersionBeforeEachSource()
    {
        using GL gl = RecordingGl.Create();
        using GraphicsDevice device = new(gl);

        using Shader shader = new(device, Vertex, Fragment);

        RecordingGl.ShaderSources.Should().Equal(
            "#version 330 core\n#line 1\n" + Vertex,
            "#version 330 core\n#line 1\n" + Fragment);
    }

    [Fact]
    public void Shader_OnEs_SendsTheEsVersionAndHighPrecisionBeforeEachSource()
    {
        const string header = "#version 300 es\nprecision highp float;\nprecision highp int;\nprecision highp sampler2D;\n#line 1\n";
        using GL gl = RecordingGl.Create();
        using GraphicsDevice device = new(gl, GraphicsProfile.Es30);

        using Shader shader = new(device, Vertex, Fragment);

        RecordingGl.ShaderSources.Should().Equal(header + Vertex, header + Fragment);
    }

    [Theory]
    [InlineData(GraphicsProfile.Core33, 3, 3, true)]
    [InlineData(GraphicsProfile.Es30, 3, 0, false)]
    public void Rules_NameTheContextAndWhatOnlyOneProfileHas(GraphicsProfile profile, int major, int minor, bool debugOutput)
    {
        GraphicsProfileRules.ContextVersion(profile).Should().Be((major, minor));
        GraphicsProfileRules.HasDebugOutput(profile).Should().Be(debugOutput);
    }

    [Fact]
    public void Device_WithoutAProfile_IsCore()
    {
        using GL gl = RecordingGl.Create();
        using GraphicsDevice device = new(gl);

        device.Profile.Should().Be(GraphicsProfile.Core33);
    }
}
