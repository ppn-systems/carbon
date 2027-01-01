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

    [Fact]
    public void Read_UnknownProfileWord_IsRefused()
    {
        Action read = () => ToolWords.Read(static name => name == "CARBON_GL_PROFILE" ? "es3" : null);

        read.Should().Throw<ArgumentException>();
    }
}
