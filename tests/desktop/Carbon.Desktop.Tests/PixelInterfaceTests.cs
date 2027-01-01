// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Ui.Skin;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The size of the interface's art pixel, and that no interface file draws a figure or an item past it (ADR-188).</summary>
public sealed partial class PixelInterfaceTests
{
    // Drawn for the title screen's camp at one texel a cell already (ADR-188 D1).
    private static readonly string[] s_paintedInCellsAlready = ["Menu/Backdrop/"];

    [Theory]
    [InlineData(1280, 720, null, null, 2)]
    [InlineData(1920, 1080, null, null, 2)]
    [InlineData(2560, 1440, null, null, 3)]
    [InlineData(2560, 1440, 1f, null, 2)]
    [InlineData(3840, 2160, null, null, 3)]
    [InlineData(1920, 1080, null, 4, 2)]
    public void ArtPixel_IsOneStepFinerThanTheWorlds_AndNoCoarserThanTheUiScaleLetsAnIconBeTold(
        int width, int height, float? uiScale, int? pixelScale, int expected)
    {
        DisplaySettings display = new() { UiScaleChoice = uiScale, PixelScaleChoice = pixelScale };

        InterfaceArtPixels.For(display, GraphicsQuality.High, width, height).Should().Be(expected);
    }

    [Theory]
    [InlineData(false, GraphicsQuality.High)]
    [InlineData(true, GraphicsQuality.Low)]
    public void WithPixelArtOff_OrOnLow_TheInterfaceDrawsAsBefore(bool pixelArt, GraphicsQuality quality)
    {
        DisplaySettings display = new() { PixelArtMode = pixelArt };

        InterfaceArtPixels.For(display, quality, 1920, 1080).Should().Be(0);
    }

    [Fact]
    public void FiguresAndItems_AreDrawnOnTheGridByInterfaceArtOnly()
    {
        string repository = DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory);
        string[] roots = ["app/Carbon.App.Hud", "app/Carbon.App.Ui", "app/Carbon.App", "desktop/Carbon.Desktop"];

        string[] offenders = [.. roots
            .SelectMany(root => Directory.EnumerateFiles(Path.Combine(repository, root), "*.cs", SearchOption.AllDirectories)
                .Select(path => (Name: Path.GetRelativePath(Path.Combine(repository, root), path).Replace('\\', '/'), Path: path)))
            .Where(static file => !file.Name.StartsWith("obj/", StringComparison.Ordinal))
            .Where(static file => !s_paintedInCellsAlready.Any(prefix => file.Name.StartsWith(prefix, StringComparison.Ordinal)))
            .Where(static file => DrawsPastTheGrid(File.ReadAllText(file.Path)))
            .Select(static file => file.Name)
            .Order(StringComparer.Ordinal)];

        offenders.Should().BeEmpty("a figure, an item or a shape list of the interface is drawn through InterfaceArt");
    }

    [Theory]
    [InlineData("VectorRigRenderer.Draw(batch, rig, at);")]
    [InlineData("GearIcon.Draw(batch, item, at, 18f);")]
    [InlineData("ShapeListPainter.Draw(batch, shapes, at, 1f);")]
    [InlineData("VectorRigRenderer\n            .DrawEntityRig(batch, rig, at);")]
    [InlineData("ShapePainter.Paint(batch, in shape, in at, in ink);")]
    [InlineData("HeldItemRenderer.Draw(batch, in hand, in arm);")]
    [InlineData("FaceRenderer.Draw(batch, at);")]
    [InlineData("RigOverlayPainter.DrawBehind(batch, rig, at);")]
    [InlineData("HairRenderer.DrawOver(batch, rig, at);")]
    public void TheGuard_FindsADirectDraw(string line) => DrawsPastTheGrid(line).Should().BeTrue();

    private static bool DrawsPastTheGrid(string text) => DirectDraw().IsMatch(text);

    [GeneratedRegex(@"\b(VectorRigRenderer|VectorPropRenderer|GearIcon|ItemShapePainter|ShapeListPainter|ShapePainter|HeldItemRenderer|FaceRenderer|RigOverlayPainter|HairRenderer)\s*\.\s*(Draw|Paint|\w+Draw|\w+Paint)\w*\s*\(")]
    private static partial Regex DirectDraw();
}
