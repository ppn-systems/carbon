// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Graphics.OpenGL.Tests;

public sealed class CoverageTextureTests
{
    [Fact]
    public void A_coverage_texture_reads_as_white_with_its_coverage_as_alpha()
    {
        using GL gl = RecordingGl.Create();

        using Texture2D texture = new(gl, new GlStateCache(gl), 4, 4, TextureFormat.Coverage8);

        RecordingGl.StateCalls
            .Where(static call => call.Name == "glTexParameteri" && call.Arg0 >= (uint)GLEnum.TextureSwizzleR && call.Arg0 <= (uint)GLEnum.TextureSwizzleA)
            .Select(static call => (GLEnum)call.Arg1)
            .Should().Equal(GLEnum.One, GLEnum.One, GLEnum.One, GLEnum.Red);
    }
}
