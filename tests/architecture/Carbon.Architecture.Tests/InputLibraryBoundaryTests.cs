// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>Only the window's implementation knows where a press comes from: everything else reads the keyboard and mouse in types of this repository.</summary>
public sealed class InputLibraryBoundaryTests
{
    private const string Library = "Silk.NET.Input";

    private const string Window = "graphics/Carbon.Graphics.Windowing.Silk/";

    /// <summary>The test that compares our numbers with the library's.</summary>
    private const string Comparison = "tests/graphics/Carbon.Graphics.Windowing.Silk.Tests/SilkInputTests.cs";

    private static readonly string[] s_areas = ["graphics", "app", "desktop", "tests/graphics", "tests/desktop"];

    [Fact]
    public void OnlyTheWindow_NamesTheInputLibrary()
    {
        List<string> violations = [.. s_areas
            .SelectMany(RepositoryLayout.ScannedFiles)
            .Where(static file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".csproj", StringComparison.Ordinal))
            .Where(static file => File.Exists(Path.Combine(RepositoryLayout.Root, file)))
            .Where(static file => Breaks(file, File.ReadAllText(Path.Combine(RepositoryLayout.Root, file))))];

        Violations.ShouldBeEmpty(violations, $"only {Window} reads {Library}; use Carbon.Graphics.Windowing.Input (Key, MouseButton, InputBuffer)");
    }

    [Theory]
    [InlineData("app/Carbon.App/Input/PressOwners.cs", "using Silk.NET.Input;", true)]
    [InlineData("tests/desktop/Carbon.Desktop.Tests/A.cs", "Silk.NET.Input.Key key;", true)]
    [InlineData("graphics/Carbon.Graphics.Ui/Carbon.Graphics.Ui.csproj", "<PackageReference Include=\"Silk.NET.Input\" />", true)]
    [InlineData("app/Carbon.App.Hud/A.cs", "using Silk.NET.Input;", true)]
    [InlineData("graphics/Carbon.Graphics.Windowing/Input/InputBuffer.cs", "using Silk.NET.Input;", true)]
    [InlineData("desktop/Carbon.Desktop/A.cs", "using Silk.NET.OpenGL;", false)]
    [InlineData("graphics/Carbon.Graphics.Windowing.Silk/Input/InputState.cs", "using Silk.NET.Input;", false)]
    [InlineData("tests/graphics/Carbon.Graphics.Windowing.Silk.Tests/SilkInputTests.cs", "using Silk.NET.Input;", false)]
    public void Rule_FindsTheLibraryOutsideTheWindow(string file, string text, bool broken)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(text);

        Breaks(file, text).Should().Be(broken);
    }

    private static bool Breaks(string file, string text) =>
        !file.StartsWith(Window, StringComparison.Ordinal)
        && !string.Equals(file, Comparison, StringComparison.Ordinal)
        && text.Contains(Library, StringComparison.Ordinal);
}
