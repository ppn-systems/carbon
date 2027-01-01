// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.ScreenshotTool;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary><c>CARBON_GL_PROFILE</c> tells the screenshot tool which OpenGL to draw with.</summary>
public sealed class CaptureProfileTests
{
    [Theory]
    [InlineData(null, GraphicsProfile.Core33)]
    [InlineData("core", GraphicsProfile.Core33)]
    [InlineData("es", GraphicsProfile.Es30)]
    public void Read_ProfileWord_ChoosesTheProfile(string? word, GraphicsProfile profile) =>
        ToolWords.Read(name => name == "CARBON_GL_PROFILE" ? word : null).Profile.Should().Be(profile);

    [Theory]
    [InlineData("3.3 (Core Profile) Mesa 25.2.8", GraphicsProfile.Core33, true)]
    [InlineData("4.6.0 NVIDIA 550.54", GraphicsProfile.Core33, true)]
    [InlineData("3.2 (Core Profile) Mesa 25.2.8", GraphicsProfile.Core33, false)]
    [InlineData("OpenGL ES 3.0 Mesa 25.2.8", GraphicsProfile.Core33, false)]
    [InlineData("OpenGL ES 3.2 Mesa 25.2.8", GraphicsProfile.Es30, true)]
    [InlineData("OpenGL ES 2.0 Mesa 25.2.8", GraphicsProfile.Es30, false)]
    [InlineData("4.5 (Core Profile) Mesa 25.2.8", GraphicsProfile.Es30, false)]
    [InlineData("Unknown", GraphicsProfile.Core33, false)]
    public void ShaderCheck_Gives_TakesTheKindAskedForInAtLeastItsVersion(string version, GraphicsProfile profile, bool given) =>
        ShaderCheck.Gives(version, profile).Should().Be(given);

    [Fact]
    public void Read_UnknownProfileWord_IsRefused()
    {
        Action read = () => ToolWords.Read(static name => name == "CARBON_GL_PROFILE" ? "es3" : null);

        read.Should().Throw<ArgumentException>();
    }
}
